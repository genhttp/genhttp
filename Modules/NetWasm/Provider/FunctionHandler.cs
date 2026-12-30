using System.Security.Claims;

using GenHTTP.Api.Content;
using GenHTTP.Api.Content.Authentication;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Authentication;
using GenHTTP.Modules.IO;

using NetWasm.UI.ServerFunctions;

namespace GenHTTP.Modules.NetWasm.Provider;

/// <summary>
/// Passes requests to the server functions and those that do
/// not address a function to the frontend.
/// </summary>
internal sealed class FunctionHandler(ServerFunctionHost functions, IHandler client) : IHandler
{

    #region Functionality

    public ValueTask PrepareAsync(IServer server) => client.PrepareAsync(server);

    public async ValueTask<IResponse?> HandleAsync(IRequest request)
    {
        using var message = Convert(request);

        var response = await functions.TryHandleAsync(message, GetUser(request));

        if (response != null)
        {
            return Convert(request, response);
        }

        if (request.Header.Path.Bytes.Span.StartsWith("/api/fn/"u8))
        {
            return null;
        }

        return await client.HandleAsync(request);
    }

    private static HttpRequestMessage Convert(IRequest request)
    {
        var header = request.Header;

        var message = new HttpRequestMessage(new HttpMethod(header.Method.ToString()), GetUri(header));

        var isRead = request.HasType(RequestMethod.Get, RequestMethod.Head);

        var body = isRead ? null : request.GetBody();

        if (body != null)
        {
            message.Content = new System.Net.Http.StreamContent(body.AsStream());
        }

        for (var i = 0; i < header.Headers.Count; i++)
        {
            var entry = header.Headers.GetStringEntry(i);

            var key = entry.Key.ToString();
            var value = entry.Value.ToString();

            if (!message.Headers.TryAddWithoutValidation(key, value))
            {
                message.Content?.Headers.TryAddWithoutValidation(key, value);
            }
        }

        return message;
    }

    private static Uri GetUri(IRequestHeader header)
    {
        var query = header.Query;

        var arguments = new string[query.Count];

        for (var i = 0; i < query.Count; i++)
        {
            var entry = query.GetStringEntry(i);

            arguments[i] = $"{entry.Key}={entry.Value}";
        }

        return new Uri($"{header.Path}?{string.Join('&', arguments)}", UriKind.Relative);
    }

    private static ClaimsPrincipal? GetUser(IRequest request)
    {
        var user = request.GetUser<IUser>();

        if (user == null)
        {
            return null;
        }

        var claims = new List<Claim> { new(ClaimTypes.Name, user.DisplayName) };

        foreach (var role in user.Roles ?? [])
        {
            claims.Add(new(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "GenHTTP"));
    }

    private static IResponse Convert(IRequest request, HttpResponseMessage response)
    {
        var builder = request.Respond()
                             .Status((ResponseStatus)response.StatusCode);

        foreach (var (key, values) in response.Headers)
        {
            foreach (var value in values)
            {
                builder.Header(key, value);
            }
        }

        foreach (var value in response.Content.Headers.Allow)
        {
            builder.Header("Allow", value);
        }

        if (response.StatusCode is System.Net.HttpStatusCode.NoContent or System.Net.HttpStatusCode.NotModified)
        {
            response.Dispose();
        }
        else
        {
            builder.Content(new FunctionContent(response));
        }

        return builder.Build();
    }

    #endregion

}
