using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;

using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Protobuf;

using ProtoBuf;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class SerializationCases
{

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(FormBook))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(ProtoBook))]
    internal static void Register(Suite suite)
    {
        suite.Add("Form encoding", async engine =>
        {
            var app = Inline.Create()
                            .Serializers(App.Serializers())
                            .Post((FormBook book) => book);

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.SendAsync("/", HttpMethod.Post, "id=4&title=Four", "application/x-www-form-urlencoded", "Id=4&Title=Four", configure: r => r.Headers.Accept.Add(new("application/x-www-form-urlencoded")));
        });

        suite.Add("Protobuf", async engine =>
        {
            var app = Inline.Create()
                            .Serializers(App.Serializers().AddProtobuf())
                            .Post((ProtoBook book) => book);

            await using var host = await TestHost.RunAsync(app, engine: engine);

            using var request = host.GetRequest("/", HttpMethod.Post);

            byte[] message = [8, 4, 18, 4, .. "Four"u8];

            request.Content = new ByteArrayContent(message) { Headers = { ContentType = new MediaTypeHeaderValue("application/protobuf") } };
            request.Headers.Accept.Add(new("application/protobuf"));

            using var response = await host.GetResponseAsync(request);

            Check.Equal("", response.IsSuccessStatusCode ? "" : await response.Content.ReadAsStringAsync());
            Check.Equal(Convert.ToHexString(message), Convert.ToHexString(await response.Content.ReadAsByteArrayAsync()));
        });
    }

    public sealed class FormBook
    {

        public int Id { get; set; }

        public string? Title { get; set; }

    }

    [ProtoContract]
    public sealed class ProtoBook
    {

        [ProtoMember(1)]
        public int Id { get; set; }

        [ProtoMember(2)]
        public string? Title { get; set; }

    }

}
