using System.Net;

using GenHTTP.Api.Content;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Controllers;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Reflection.Operations;
using GenHTTP.Modules.Webservices;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class ServiceCases
{
    private static readonly Book Sample = new(1, "SPQR");

    internal static void Register(Suite suite)
    {
        suite.Add("Functional: arguments", async engine =>
        {
            var app = Inline.Create()
                            .Serializers(App.Serializers())
                            .Get("/path/:id", (int id) => id + 1)
                            .Get("/regex/(?<id>[0-9]+)", (int id) => id + 1)
                            .Get("/query", (int a, long b, string c, bool d, double? e, Genre f, DateOnly g, Guid h) => $"{a}|{b}|{c}|{d}|{e}|{f}|{g:yyyy-MM-dd}|{h}")
                            .Get("/defaults", (int a = 4, Genre f = Genre.History, Genre? n = null) => $"{a}|{f}|{n}")
                            .Get("/request", (IRequest request, IHandler _) => request.Header.Method.ToString())
                            .Post("/body", (Book book) => book with { Id = book.Id + 1 })
                            .Post("/primitive", ([FromBody] int value) => value + 1)
                            .Post("/stream", (Stream stream) => stream.Length);

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/path/41", "42");
            await host.GetAsync("/regex/41", "42");
            await host.GetAsync("/query?a=1&b=2&c=x&d=1&e=1.5&f=History&g=2026-12-30&h=b7a25261-e029-d689-78bb-f290df0a62fc", "1|2|x|True|1.5|History|2026-12-30|b7a25261-e029-d689-78bb-f290df0a62fc");
            await host.GetAsync("/defaults", "4|History|");
            await host.GetAsync("/defaults?a=", "4|History|");
            await host.GetAsync("/request", "GET");
            await host.SendAsync("/body", HttpMethod.Post, """{"id":1,"title":"A"}""", "application/json", """{"id":2,"title":"A"}""");
            await host.SendAsync("/primitive", HttpMethod.Post, "41", "text/plain", "42");
            await host.SendAsync("/stream", HttpMethod.Post, "abc", "text/plain", "3");
        });

        suite.Add("Functional: results", async engine =>
        {
            var app = Inline.Create()
                            .Serializers(App.Serializers())
                            .Get("/void", () => { })
                            .Get("/task", () => Task.CompletedTask)
                            .Get("/value-task", () => ValueTask.CompletedTask)
                            .Get("/async-void", async () => { await Task.Yield(); })
                            .Get("/int", () => 42)
                            .Get("/enum", () => Genre.History)
                            .Get("/date", () => new DateOnly(2026, 12, 30))
                            .Get("/list", () => new List<Book> { Sample })
                            .Get("/task-string", () => Task.FromResult("async"))
                            .Get("/task-int", () => Task.FromResult(42))
                            .Get("/task-book", () => Task.FromResult(Sample))
                            .Get("/task-list", async () => { await Task.Yield(); return new List<Book> { Sample }; })
                            .Get("/value-task-int", () => new ValueTask<int>(42))
                            .Get("/value-task-bool", () => new ValueTask<bool>(true))
                            .Get("/value-task-enum", () => new ValueTask<Genre>(Genre.History))
                            .Get("/value-task-book", async ValueTask<Book?> () => { await Task.Yield(); return Sample; })
                            .Get("/value-task-null", () => new ValueTask<Book?>((Book?)null))
                            .Get("/result", () => new Result<Book>(Sample).Status(ResponseStatus.Created).Header("X-Custom", "1"))
                            .Get("/async-result", async () => { await Task.Yield(); return new Result<Book>(Sample).Status(ResponseStatus.Created); })
                            .Get("/stream", () => new MemoryStream("streamed"u8.ToArray()))
                            .Get("/handler", () => Content.From(Resource.FromString("handled")))
                            .Get("/async-handler", async () => { await Task.Yield(); return Content.From(Resource.FromString("handled")); })
                            .Get("/response", (IRequest request) => request.Respond().Content("responded").Build())
                            .Get("/async-response", async (IRequest request) => { await Task.Yield(); return request.Respond().Content("responded"); });

            await using var host = await TestHost.RunAsync(app, engine: engine);

            var errors = new List<string>();

            foreach (var (path, expected, status) in new[]
                     {
                         ("/void", "", HttpStatusCode.NoContent),
                         ("/task", "", HttpStatusCode.NoContent),
                         ("/value-task", "", HttpStatusCode.NoContent),
                         ("/async-void", "", HttpStatusCode.NoContent),
                         ("/int", "42", HttpStatusCode.OK),
                         ("/enum", "History", HttpStatusCode.OK),
                         ("/date", "2026-12-30", HttpStatusCode.OK),
                         ("/list", """[{"id":1,"title":"SPQR"}]""", HttpStatusCode.OK),
                         ("/task-string", "async", HttpStatusCode.OK),
                         ("/task-int", "42", HttpStatusCode.OK),
                         ("/task-book", "SPQR", HttpStatusCode.OK),
                         ("/task-list", "SPQR", HttpStatusCode.OK),
                         ("/value-task-int", "42", HttpStatusCode.OK),
                         ("/value-task-bool", "1", HttpStatusCode.OK),
                         ("/value-task-enum", "History", HttpStatusCode.OK),
                         ("/value-task-book", "SPQR", HttpStatusCode.OK),
                         ("/value-task-null", "", HttpStatusCode.NoContent),
                         ("/result", "SPQR", HttpStatusCode.Created),
                         ("/async-result", "SPQR", HttpStatusCode.Created),
                         ("/stream", "streamed", HttpStatusCode.OK),
                         ("/handler", "handled", HttpStatusCode.OK),
                         ("/async-handler", "handled", HttpStatusCode.OK),
                         ("/response", "responded", HttpStatusCode.OK),
                         ("/async-response", "responded", HttpStatusCode.OK)
                     })
            {
                try
                {
                    await host.GetAsync(path, expected, status);
                }
                catch (Exception e)
                {
                    errors.Add(e.Message);
                }
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
            }
        });

        suite.Add("Functional: results declared as object", async engine =>
        {
            // generated code does not await such results
            var app = Inline.Create()
                            .Serializers(App.Serializers())
                            .ExecutionMode(ExecutionMode.Reflection)
                            .Get("/completed", object () => Task.CompletedTask)
                            .Get("/void", object () => YieldAsync())
                            .Get("/task", object () => Task.FromResult(Sample))
                            .Get("/value-task", object () => ValueTask.FromResult(Sample))
                            .Get("/value-task-struct", object () => ValueTask.FromResult(new Position(1, 2)));

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/completed", "", HttpStatusCode.NoContent);
            await host.GetAsync("/void", "", HttpStatusCode.NoContent);
            await host.GetAsync("/task", "SPQR");
            await host.GetAsync("/value-task", "SPQR");
            await host.GetAsync("/value-task-struct", """{"x":1,"y":2}""");
        });

        suite.Add("Webservice", async engine =>
        {
            var app = Layout.Create()
                            .AddService<BookService>("books", serializers: App.Serializers());

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/books/", """[{"id":1,"title":"SPQR"}]""");
            await host.GetAsync("/books/1", "SPQR");
            await host.GetAsync("/books/2", "There is no such book", HttpStatusCode.NotFound);
            await host.SendAsync("/books/", HttpMethod.Put, """{"id":7,"title":"New","genre":1}""", "application/json", """{"id":7,"title":"New","genre":1}""");
            await host.SendAsync("/books/", HttpMethod.Put, "{", "application/json", "Failed to deserialize request body", HttpStatusCode.BadRequest);
        });

        suite.Add("Controller", async engine =>
        {
            var app = Layout.Create()
                            .AddController<BookController>("books", serializers: App.Serializers());

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/books/", "SPQR");
            await host.GetAsync("/books/details/3/", """{"id":3,"title":"SPQR"}""");
            await host.SendAsync("/books/create/", HttpMethod.Post, """{"id":7,"title":"New"}""", "application/json", "New");
        });

        suite.Add("Interceptors", async engine =>
        {
            var app = Inline.Create().Get([Guard("nope")] () => "never");

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/", "nope");
        });
    }

    private static async Task YieldAsync() => await Task.Yield();

    public sealed class BookService
    {

        [ResourceMethod]
        public List<Book> List() => [Sample];

        [ResourceMethod(":id")]
        public async Task<Book> Get(int id)
        {
            await Task.Yield();

            return id == 1 ? Sample : throw new ProviderException(ResponseStatus.NotFound, "There is no such book");
        }

        [ResourceMethod(Method.Put)]
        public ValueTask<Book> Add(Book book) => new(book);

    }

    public sealed class BookController
    {

        [ControllerAction(Method.Get)]
        public List<Book> Index() => [Sample];

        [ControllerAction(Method.Get)]
        public async ValueTask<Book> Details([FromPath] int id)
        {
            await Task.Yield();

            return Sample with { Id = id };
        }

        [ControllerAction(Method.Post)]
        public Book Create(Book book) => book;

    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class GuardAttribute(string message) : InterceptWithAttribute<GuardInterceptor>
    {

        public string Message => message;

    }

    public sealed class GuardInterceptor : IOperationInterceptor
    {
        private string? _message;

        public void Configure(object attribute) => _message = ((GuardAttribute)attribute).Message;

        public ValueTask<InterceptionResult?> InterceptAsync(IRequest request, Operation operation, IReadOnlyDictionary<ByteString, object?> arguments)
            => new(new InterceptionResult(_message));

    }

}
