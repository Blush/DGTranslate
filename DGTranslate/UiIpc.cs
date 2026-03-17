using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DGTranslate;

internal static class UiIpcContract
{
    public const string PipeName = "DGTranslate.UI.IPC.v1";
    public const string MutexName = @"Local\DGTranslate.UI.Singleton.v1";
    public const string AgentMutexName = @"Local\DGTranslate.Agent.Singleton.v1";
}

internal static class UiIpcClient
{
    public static bool TryShowRunningInstance(string? initialText, int retries = 5, int delayMs = 100)
    {
        return TrySendCommand("SHOW", initialText ?? string.Empty, retries, delayMs);
    }

    public static bool TryShutdownRunningInstance(int retries = 3, int delayMs = 80)
    {
        return TrySendCommand("SHUTDOWN", string.Empty, retries, delayMs);
    }

    private static bool TrySendCommand(string command, string payload, int retries, int delayMs)
    {
        if (retries < 1)
        {
            retries = 1;
        }

        for (int attempt = 0; attempt < retries; attempt++)
        {
            try
            {
                using var client = new NamedPipeClientStream(
                    ".",
                    UiIpcContract.PipeName,
                    PipeDirection.Out,
                    PipeOptions.None);

                client.Connect(80);

                using var writer = new BinaryWriter(client, Encoding.UTF8, leaveOpen: true);
                writer.Write(command);
                writer.Write(payload);
                writer.Flush();
                return true;
            }
            catch
            {
                if (attempt < retries - 1)
                {
                    Thread.Sleep(delayMs);
                }
            }
        }

        return false;
    }
}

internal sealed class UiInstanceGate : IDisposable
{
    private readonly Mutex? _mutex;

    private UiInstanceGate(Mutex? mutex, bool isPrimary)
    {
        _mutex = mutex;
        IsPrimary = isPrimary;
    }

    public bool IsPrimary { get; }

    public static UiInstanceGate TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, UiIpcContract.MutexName, out var createdNew);
        if (createdNew)
        {
            return new UiInstanceGate(mutex, true);
        }

        mutex.Dispose();
        return new UiInstanceGate(null, false);
    }

    public void Dispose()
    {
        if (_mutex == null)
        {
            return;
        }

        try
        {
            _mutex.ReleaseMutex();
        }
        catch
        {
        }

        _mutex.Dispose();
    }
}

internal sealed class AgentInstanceGate : IDisposable
{
    private readonly Mutex? _mutex;

    private AgentInstanceGate(Mutex? mutex, bool isPrimary)
    {
        _mutex = mutex;
        IsPrimary = isPrimary;
    }

    public bool IsPrimary { get; }

    public static AgentInstanceGate TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, UiIpcContract.AgentMutexName, out var createdNew);
        if (createdNew)
        {
            return new AgentInstanceGate(mutex, true);
        }

        mutex.Dispose();
        return new AgentInstanceGate(null, false);
    }

    public void Dispose()
    {
        if (_mutex == null)
        {
            return;
        }

        try
        {
            _mutex.ReleaseMutex();
        }
        catch
        {
        }

        _mutex.Dispose();
    }
}

internal sealed class UiIpcServer : IDisposable
{
    private readonly Action<string?> _onShowRequested;
    private readonly Action _onShutdownRequested;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loopTask;

    public UiIpcServer(Action<string?> onShowRequested, Action onShutdownRequested)
    {
        _onShowRequested = onShowRequested;
        _onShutdownRequested = onShutdownRequested;
    }

    public void Start()
    {
        _loopTask = Task.Run(ListenLoopAsync);
    }

    public void Dispose()
    {
        _cts.Cancel();
        try
        {
            _loopTask?.GetAwaiter().GetResult();
        }
        catch
        {
        }
        _cts.Dispose();
    }

    private async Task ListenLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    UiIpcContract.PipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(_cts.Token);

                using var reader = new BinaryReader(server, Encoding.UTF8, leaveOpen: true);
                var command = reader.ReadString();
                if (string.Equals(command, "SHOW", StringComparison.Ordinal))
                {
                    var text = reader.ReadString();
                    _onShowRequested(string.IsNullOrWhiteSpace(text) ? null : text);
                    continue;
                }

                if (string.Equals(command, "SHUTDOWN", StringComparison.Ordinal))
                {
                    _ = reader.ReadString();
                    _onShutdownRequested();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(50, _cts.Token).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }
}
