using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

using NetWasm.UI.ServerFunctions;

namespace Demo.Shared;

public sealed record ChatMessage(string Text, string SentAt);

public interface IChatApi : IServerContract
{

    Task SendAsync([StringLength(200, MinimumLength = 1)] string text, CancellationToken cancellationToken);

    [Query]
    IAsyncEnumerable<ChatMessage> ListenAsync(CancellationToken cancellationToken);

}
