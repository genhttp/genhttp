using GenHTTP.Api.Content;

namespace GenHTTP.Modules.NetWasm.Provider;

internal sealed class RevalidationConcernBuilder : IConcernBuilder
{

    public IConcern Build(IHandler content) => new RevalidationConcern(content);

}
