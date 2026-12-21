namespace GenHTTP.Modules.Reflection;

public enum Method
{

    /// <summary>
    /// Requests a representation of the target resource (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.1">RFC 9110</see>).
    /// </summary>
    Get,

    /// <summary>
    /// Same as GET, but the server responds without a body (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.2">RFC 9110</see>).
    /// </summary>
    Head,

    /// <summary>
    /// Asks the target resource to process the enclosed content according to its own semantics (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.3">RFC 9110</see>).
    /// </summary>
    Post,

    /// <summary>
    /// Creates or replaces the state of the target resource with the enclosed content (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.4">RFC 9110</see>).
    /// </summary>
    Put,

    /// <summary>
    /// Asks the server to remove the target resource (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.5">RFC 9110</see>).
    /// </summary>
    Delete,

    /// <summary>
    /// Requests a tunnel to the destination given by the request target, e.g. through a proxy (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.6">RFC 9110</see>).
    /// </summary>
    Connect,

    /// <summary>
    /// Requests the communication options available for the target resource, e.g. in a CORS preflight (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.7">RFC 9110</see>).
    /// </summary>
    Options,

    /// <summary>
    /// Asks the server to echo the received request, for testing and diagnostics (<see href="https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.8">RFC 9110</see>).
    /// </summary>
    Trace,

    /// <summary>
    /// Applies partial modifications to the target resource (<see href="https://www.rfc-editor.org/rfc/rfc5789.html">RFC 5789</see>).
    /// </summary>
    Patch,

    /// <summary>
    /// Asks the target resource to answer the query enclosed in the request body, safely and idempotently like GET (<see href="https://www.rfc-editor.org/rfc/rfc10008.html">RFC 10008</see>).
    /// </summary>
    Query

}
