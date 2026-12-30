namespace GenHTTP.Engine.Boring;

/// <summary>How the Boring engine itself is tuned, beneath what the bindings decide.</summary>
public sealed record EngineOptions
{
    internal static readonly EngineOptions Default = new();

    /// <summary>The reactor threads, which wait for and accept connections.</summary>
    public ReactorOptions Reactor { get; init; } = new();

    /// <summary>The TCP listener and its TLS.</summary>
    public TcpTransportOptions Tcp { get; init; } = new();
}

/// <summary>The reactor threads: how many, and what they read with.</summary>
public sealed record ReactorOptions
{
    /// <summary>
    /// Reactor threads. Each has its own epoll set and listener per port, and only waits, accepts and hands what is
    /// ready to the thread pool, where requests are served. One per 8 cores by default.
    /// </summary>
    public int ReactorCount { get; init; } = Math.Max(1, Environment.ProcessorCount / 8);

    /// <summary>
    /// Bytes per receive buffer. The buffers are pooled across the server, and a connection holds one only while it
    /// has data its handler has not read yet.
    /// </summary>
    public int RecvBufferSize { get; init; } = 16 * 1024;

    /// <summary>Events one epoll_wait takes at most.</summary>
    public int MaxEventsPerWait { get; init; } = 512;
}

/// <summary>The TCP listener and its TLS, from the listen backlog to the kTLS switches.</summary>
public sealed record TcpTransportOptions
{
    /// <summary>How long a client has to complete its TLS handshake, in milliseconds.</summary>
    public int HandshakeTimeoutMs { get; init; } = 10_000;

    /// <summary>The TLS 1.3 cipher suites, in BoringSSL's syntax; BoringSSL's defaults when unset.</summary>
    public string? CipherSuites { get; init; }

    /// <summary>The TLS 1.2 cipher list, in BoringSSL's syntax; BoringSSL's defaults when unset.</summary>
    public string? CipherList { get; init; }

    /// <summary>
    /// Hands a TLS connection's sending to the kernel after its handshake (kTLS), so a response is encrypted on send.
    /// </summary>
    /// <remarks>
    /// Needs the kernel's <c>tls</c> module: without it the server's start fails, rather than every connection after its
    /// handshake. kTLS is TLS 1.3 only: a secure port that would otherwise serve TLS 1.2, as one bound with <c>Bind</c>'s
    /// defaults does, serves TLS 1.3 alone and refuses TLS 1.2 clients, with a warning at startup; bind it with
    /// <c>SslProtocols.Tls13</c> to say so. It is granted per connection: a client that half-closes with its handshake is
    /// served by userspace TLS.
    /// </remarks>
    public bool TxKernelTls { get; init; }

    /// <summary>
    /// Hands a TLS connection's receiving to the kernel as well, so requests are decrypted on receive. Experimental.
    /// </summary>
    /// <remarks>
    /// Needs <see cref="TxKernelTls"/>: without it the server's start fails. A client that sends a TLS 1.3 KeyUpdate
    /// loses the connection, and a record that fails to decrypt ends the connection without an alert.
    /// </remarks>
    public bool RxKernelTls { get; init; }

    /// <summary>The accept queue depth of each listener.</summary>
    public int ListenBacklog { get; init; } = 1024;

    /// <summary>
    /// The write buffer each connection starts with. It grows to hold whatever a response writes before its flush, and a
    /// connection keeps it while it lives.
    /// </summary>
    public int WriteSlabSize { get; init; } = 16 * 1024;

    /// <summary>
    /// Close a connection whose client has been silent this long: idle between requests, or partway through one. 0 (the
    /// default) disables it.
    /// </summary>
    /// <remarks>
    /// The time a handler spends producing a response does not count, so a slow handler keeps its connection. The same
    /// clock bounds how long a client has to close a connection the server ended.
    ///
    /// Off by default because this listener also carries upgraded connections, and an idle websocket is a healthy one:
    /// the transport cannot tell it from an idle keep-alive connection, so the framework does not guess on your behalf.
    /// Turn it on if you serve no upgrades, or set it comfortably above your websocket ping interval.
    /// </remarks>
    public int ReadTimeoutMs { get; init; }

    /// <summary>
    /// Close a connection whose response has waited this long on a client that stopped reading. 0 (the default)
    /// disables it.
    /// </summary>
    /// <remarks>
    /// This is what bounds a client that stops reading: its window shuts, the send never completes, and without a clock
    /// the connection is pinned for as long as the peer cares to hold it. Size it against your slowest legitimate
    /// response rather than against a stall.
    /// </remarks>
    public int SendTimeoutMs { get; init; }
}
