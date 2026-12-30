using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using GenHTTP.Api.Content.Authentication;

using GenHTTP.Modules.Authentication;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Reflection.Injectors;

using Microsoft.IdentityModel.Tokens;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class AuthenticationCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("Basic authentication", async engine =>
        {
            var app = Content.From(Resource.FromString("secured"))
                             .Authentication(BasicAuthentication.Create().Add("user", "password"));

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/", "", HttpStatusCode.Unauthorized);
            await host.GetAsync("/", "secured", configure: r => r.Headers.Authorization = new("Basic", Convert.ToBase64String("user:password"u8)));
        });

        suite.Add("API key, roles and user injection", async engine =>
        {
            var auth = ApiKeyAuthentication.Create()
                                           .Authenticator((_, key) => new(key == "none" ? null : new AppUser(key, [key])));

            var app = Inline.Create()
                            .Injectors(Injection.Default().Add(new UserInjector<AppUser>()))
                            .Get((AppUser user) => user.DisplayName)
                            .Get("/admin", [RequireRole("ADMIN")] () => "granted")
                            .Authentication(auth);

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/", "", HttpStatusCode.Unauthorized);
            await host.GetAsync("/", "alice", configure: r => r.Headers.Add("X-API-Key", "alice"));
            await host.GetAsync("/admin", "", HttpStatusCode.Forbidden, r => r.Headers.Add("X-API-Key", "alice"));
            await host.GetAsync("/admin", "granted", configure: r => r.Headers.Add("X-API-Key", "admin"));
        });

        suite.Add("Bearer authentication", async engine =>
        {
            using var rsa = RSA.Create(2048);

            var key = new RsaSecurityKey(rsa) { KeyId = "key" };

            var parameters = rsa.ExportParameters(false);

            string? issuerUrl = null;

            var issuer = Inline.Create()
                               .Get("/.well-known/openid-configuration", () => Content.From(Resource.FromString($$"""{"issuer":"{{issuerUrl}}","jwks_uri":"{{issuerUrl}}/keys"}""")))
                               .Get("/keys", () => Content.From(Resource.FromString($$"""{"keys":[{"kty":"RSA","use":"sig","kid":"key","n":"{{Base64UrlEncoder.Encode(parameters.Modulus!)}}","e":"{{Base64UrlEncoder.Encode(parameters.Exponent!)}}"}]}""")));

            await using var issuerHost = await TestHost.RunAsync(issuer, engine: engine);

            issuerUrl = issuerHost.GetUrl();

            var auth = BearerAuthentication.Create()
                                           .Issuer(issuerUrl)
                                           .Audience("app")
                                           .UserMapping((_, token) => new(new AppUser(token.Subject, [])));

            var app = Inline.Create()
                            .Injectors(Injection.Default().Add(new UserInjector<AppUser>()))
                            .Get((AppUser user) => user.DisplayName)
                            .Add(auth);

            await using var host = await TestHost.RunAsync(app, engine: engine);

            var token = new JwtSecurityToken(issuerUrl, "app", [new Claim("sub", "alice")], expires: DateTime.UtcNow.AddMinutes(5), signingCredentials: new(key, SecurityAlgorithms.RsaSha256));

            var encoded = new JwtSecurityTokenHandler().WriteToken(token);

            await host.GetAsync("/", "", HttpStatusCode.Unauthorized);
            await host.GetAsync("/", "alice", configure: r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", encoded));
            await host.GetAsync("/", "", HttpStatusCode.Unauthorized, r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", encoded[..^8] + "AAAAAAAA"));
        });
    }

    public sealed record AppUser(string DisplayName, string[]? Roles) : IUser;

}
