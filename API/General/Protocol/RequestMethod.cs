namespace GenHTTP.Api.Protocol;

/// <summary>Represents an HTTP request method (verb).</summary>
[MemoryView]
public readonly partial struct RequestMethod
{

    #region Known Methods

    public static readonly RequestMethod Get = new("GET");

    public static readonly RequestMethod Head = new("HEAD");

    public static readonly RequestMethod Post = new("POST");

    public static readonly RequestMethod Put = new("PUT");

    public static readonly RequestMethod Delete = new("DELETE");

    public static readonly RequestMethod Connect = new("CONNECT");

    public static readonly RequestMethod Options = new("OPTIONS");

    public static readonly RequestMethod Trace = new("TRACE");

    public static readonly RequestMethod Patch = new("PATCH");

    /// <summary>
    /// A safe and idempotent request that carries its query in the request body,
    /// e.g. a search filter that would be too complex to be passed via the URL.
    /// </summary>
    /// <remarks>
    /// See <see href="https://www.rfc-editor.org/rfc/rfc10008.html">RFC 10008</see>.
    /// </remarks>
    public static readonly RequestMethod Query = new("QUERY");

    #endregion

}
