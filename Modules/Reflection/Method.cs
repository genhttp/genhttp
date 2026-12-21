namespace GenHTTP.Modules.Reflection;

public enum Method
{

    Get,

    Head,

    Post,

    Put,

    Delete,

    Connect,

    Options,

    Trace,

    Patch,

    /// <summary>
    /// A safe and idempotent request that carries its query in the request body.
    /// </summary>
    Query

}
