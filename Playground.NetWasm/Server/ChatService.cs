using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

using Demo.Shared;

public sealed class ChatService : IChatApi
{
    private readonly ConcurrentDictionary<Channel<ChatMessage>, byte> _listeners = [];

    public Task SendAsync(string text, CancellationToken cancellationToken)
    {
        var message = new ChatMessage(text, DateTime.Now.ToString("HH:mm:ss"));

        foreach (var listener in _listeners.Keys)
        {
            listener.Writer.TryWrite(message);
        }

        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<ChatMessage> ListenAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateBounded<ChatMessage>(100);

        _listeners.TryAdd(channel, 0);

        Console.WriteLine($"[chat] joined, {_listeners.Count} listening");

        try
        {
            yield return new ChatMessage("You joined the chat", DateTime.Now.ToString("HH:mm:ss"));

            await foreach (var message in channel.Reader.ReadAllAsync(cancellationToken))
            {
                yield return message;
            }
        }
        finally
        {
            _listeners.TryRemove(channel, out _);

            Console.WriteLine($"[chat] left, {_listeners.Count} listening");
        }
    }

}
