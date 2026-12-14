using System.Buffers;
using System.IO.Pipelines;
using System.Net;
using System.Security.Cryptography.X509Certificates;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Engine.Shared.Types;

using Glyph11;
using Glyph11.Parser;
using Glyph11.Parser.UltraHardened;
using Glyph11.Protocol;

using GenHTTP.Engine.Boring.Protocol.Responses;

using Microsoft.Extensions.ObjectPool;

using Connection = GenHTTP.Api.Protocol.Connection;

using StringContent = GenHTTP.Modules.IO.Strings.StringContent;

namespace GenHTTP.Engine.Boring.Protocol.Drivers.Tcp;

/// <summary>Serves HTTP/1.1 on one connection, request after request.</summary>
internal static class Http1Driver
{
    private static readonly ParserLimits Limits = ParserLimits.Default;

    private static readonly ByteString KeepAliveValue = new("Keep-Alive");

    // Shared by every thread: a connection's requests run wherever the thread pool puts them.
    private static readonly DefaultObjectPool<Request> RequestPool = new(new RequestPolicy(), 1024);

    // Serves requests off one connection until the client closes it, keep-alive says no, or the server stops.
    internal static async Task RunAsync(IServer server, IEndPoint endPoint, IDuplexPipe pipe, IPAddress? remoteAddress,
        X509Certificate? clientCertificate)
    {
        var reader = pipe.Input;
        var writer = pipe.Output;

        var request = RequestPool.Get();
        var into = request.Source;

        Exception? fault = null;

        try
        {
            var dataRemaining = false;
            ReadResult readResult = default;

            while (server.Running)
            {
                if (!dataRemaining)
                {
                    readResult = await reader.ReadAsync();
                }

                dataRemaining = false;

                var buffer = readResult.Buffer;

                if (!TryParseRequest(ref buffer, into))
                {
                    reader.AdvanceTo(readResult.Buffer.Start, readResult.Buffer.End);
                    if (readResult.IsCompleted)
                    {
                        break;
                    }
                    continue;
                }

                request.Apply(server, endPoint, reader, buffer.Start, remoteAddress, clientCertificate, writer);

                var keepAlive = await HandleRequestAsync(server, writer, request);

                if (!keepAlive || !await request.FinishAsync())
                {
                    await writer.FlushAsync();
                    break;
                }

                request.Reset();

                if (readResult.IsCompleted)
                {
                    break;
                }

                if (reader.TryRead(out var next)) // pipeline mode (more data available)
                {
                    readResult = next;
                    dataRemaining = true;
                }
                else
                {
                    await writer.FlushAsync();
                }
            }
        }
        catch (HttpParseException pe)
        {
            await SendErrorAsync(server, writer, pe, (ResponseStatus)pe.StatusCode);
        }
        catch (ConnectionClosedException)
        {
            // The client went away mid-response: nobody is left to answer, and that is no fault.
        }
        catch (Exception e)
        {
            // A content that failed after its head, say: the answer is cut, so it ends with the FIN alone rather than a
            // close_notify that would pass it off as whole. The fault goes on to Boring, which reports it.
            fault = e;
            throw;
        }
        finally
        {
            await TcpDriver.CloseAsync(pipe, fault);

            RequestPool.Return(request);
        }
    }

    private static async ValueTask SendErrorAsync(IServer server, PipeWriter writer, Exception e, ResponseStatus status)
    {
        try
        {
            var message = server.Development ? e.ToString() : e.Message;

            var response = new ResponseBuilder()
                           .Status(status)
                           .Connection(Connection.Close)
                           .Content(new StringContent(message))
                           .Build();

            await Http1Responder.WriteAsync(writer, null, response, keepAlive: false, headRequest: false, http10: false);

            await writer.FlushAsync();
        }
        catch
        {
            /* no recovery here */
        }
    }

    // Parses one request head: full RFC validation plus smuggling hardening.
    private static bool TryParseRequest(ref ReadOnlySequence<byte> buffer, BinaryRequest into)
    {
        if (!UltraHardenedParser.TryParseRequestHeader(ref buffer, into, Limits, out var consumed))
        {
            return false;
        }

        buffer = buffer.Slice(consumed);
        return true;
    }

    // Runs one request through the handler chain and writes the response; returns whether the connection lives on.
    private static async ValueTask<bool> HandleRequestAsync(IServer server, PipeWriter writer, Request request)
    {
        var header = request.Header;

        var headRequest = header.Method == RequestMethod.Head;

        var http10 = header.Protocol == HttpProtocol.Http10;

        var connectionHeader = header.Headers.GetEntry(KnownHeaders.Connection);

        var keepAliveRequested = true;

        if (connectionHeader is not null)
        {
            keepAliveRequested = connectionHeader == KeepAliveValue;
        }
        else if (http10)
        {
            keepAliveRequested = false;
        }

        var response = await server.Handler.HandleAsync(request) ?? throw new InvalidOperationException("The root request handler did not return a response");

        var closeRequested = response.Mode is Connection.Close or Connection.Upgrade;

        // HTTP/1.0 has no chunked coding, so a body of unknown length can only end with the connection.
        var closeDelimited = http10 && !headRequest && response.Content != null && response.Content.Length == null;

        var keepAlive = keepAliveRequested && !closeRequested && !closeDelimited;

        await Http1Responder.WriteAsync(writer, request, response, keepAlive, headRequest, http10);

        return keepAlive;
    }
}
