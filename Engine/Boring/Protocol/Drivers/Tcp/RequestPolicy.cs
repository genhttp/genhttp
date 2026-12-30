using GenHTTP.Engine.Shared.Types;

using Microsoft.Extensions.ObjectPool;

namespace GenHTTP.Engine.Boring.Protocol.Drivers.Tcp;

internal sealed class RequestPolicy : PooledObjectPolicy<Request>
{

    public override Request Create() => new();

    public override bool Return(Request obj)
    {
        obj.Reset();

        return true;
    }

}
