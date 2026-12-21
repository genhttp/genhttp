namespace GenHTTP.Api.Protocol;

/// <summary>Represents an HTTP request method (verb).</summary>
[MemoryView]
public readonly partial struct RequestMethod
{

    #region Known Methods

    /// <summary>
    /// Requests a representation of the target resource (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.1">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Get = new("GET");

    /// <summary>
    /// Same as GET, but the server responds without a body (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.2">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Head = new("HEAD");

    /// <summary>
    /// Asks the target resource to process the enclosed content according to its own semantics (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.3">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Post = new("POST");

    /// <summary>
    /// Creates or replaces the state of the target resource with the enclosed content (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.4">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Put = new("PUT");

    /// <summary>
    /// Asks the server to remove the target resource (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.5">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Delete = new("DELETE");

    /// <summary>
    /// Requests a tunnel to the destination given by the request target, e.g. through a proxy (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.6">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Connect = new("CONNECT");

    /// <summary>
    /// Requests the communication options available for the target resource, e.g. in a CORS preflight (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.7">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Options = new("OPTIONS");

    /// <summary>
    /// Asks the server to echo the received request, for testing and diagnostics (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.8">RFC 9110</see>).
    /// </summary>
    public static readonly RequestMethod Trace = new("TRACE");

    /// <summary>
    /// Applies partial modifications to the target resource (<see href="https://www.rfc-editor.org/rfc/rfc5789.html">RFC 5789</see>).
    /// </summary>
    public static readonly RequestMethod Patch = new("PATCH");

    /// <summary>
    /// Asks the target resource to answer the query enclosed in the request body, safely and idempotently like GET (<see href="https://www.rfc-editor.org/rfc/rfc10008.html">RFC 10008</see>).
    /// </summary>
    public static readonly RequestMethod Query = new("QUERY");

    #endregion

}
