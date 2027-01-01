using AlmightyShogun.Utils;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Owns the console input loop and forwards complete input lines to the command dispatcher.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>1.0.0</since>
internal sealed class ConsoleCommandHandler : IConsoleCommandHandler
{
    /// <inheritdoc />
    public event EventHandler<ConsoleCommandErrorEvent>? CommandFailed;

    /// <summary>
    /// The active console reader thread, or <c>null</c> when no reader remains.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private Thread? _readerThread;

    /// <summary>
    /// Cancels the active command loop and indicates whether one is running.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private CancellationTokenSource? _stopSource;

    /// <summary>
    /// Synchronizes access to the handler lifecycle state.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Lock _lifecycleGate = new();

    /// <summary>
    /// Dispatches non-empty input lines to registered commands.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly ConsoleCommandDispatcher _dispatcher;

    /// <summary>
    /// The logger used for input-loop and lifecycle failures.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    private readonly ILogger<ConsoleCommandHandler> _logger;

    /// <summary>
    /// Creates a console command handler.
    /// </summary>
    ///
    /// <param name="logger">The logger used for input-loop and lifecycle failures.</param>
    /// <param name="dispatcher">The dispatcher that runs each input line.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public ConsoleCommandHandler(ILogger<ConsoleCommandHandler> logger, ConsoleCommandDispatcher dispatcher)
    {
        _logger = logger;
        _dispatcher = dispatcher;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        CancellationTokenSource stopSource;

        lock (_lifecycleGate)
        {
            if (_stopSource is not null)
            {
                _logger.LogError("Cannot start the console command handler because it is already running.");

                return;
            }

            if (_readerThread is not null)
            {
                _logger.LogError("Cannot start the console command handler because the previous console reader is still stopping.");

                return;
            }

            stopSource = _stopSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        bool? previousTreatControlCAsInput = null;

        try
        {
            try
            {
                previousTreatControlCAsInput = Console.TreatControlCAsInput;

                Console.TreatControlCAsInput = false;
            }
            catch (IOException) { }

            Channel<string> lines = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = true
            });

            var requests = new SemaphoreSlim(0, 1);
            var readerStop = new CancellationTokenSource();

            // Only the reader thread disposes readerStop and requests. If the thread never starts, neither holds an
            // unmanaged resource (no wait handle, no registration), so they are left to the garbage collector.
            var reader = new Thread(() =>
            {
                try
                {
                    ReadLines(lines.Writer, requests, readerStop.Token);
                }
                finally
                {
                    lock (_lifecycleGate)
                    {
                        if (ReferenceEquals(_readerThread, Thread.CurrentThread))
                        {
                            _readerThread = null;
                        }

                        readerStop.Dispose();
                        requests.Dispose();
                    }
                }
            })
            {
                IsBackground = true,
                Name = "Console command reader"
            };

            var readerStarted = false;

            lock (_lifecycleGate)
            {
                _readerThread = reader;
            }

            try
            {
                reader.Start();

                readerStarted = true;

                while (!stopSource.IsCancellationRequested)
                {
                    string input;

                    requests.Release();

                    try
                    {
                        input = await lines.Reader.ReadAsync(stopSource.Token);
                    }
                    catch (OperationCanceledException) when (stopSource.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (ChannelClosedException exception) when (exception.InnerException is null)
                    {
                        break;
                    }

                    if (string.IsNullOrWhiteSpace(input)) continue;

                    try
                    {
                        // Redirected input has no echo to erase, so erasing the last line would remove real output.
                        if (!Console.IsInputRedirected)
                        {
                            ConsoleUtils.RemoveLastLine();
                        }

                        if (await _dispatcher.DispatchAsync(input, stopSource.Token) is { } failure)
                        {
                            EmitCommandFailed(failure);
                        }
                    }
                    catch (OperationCanceledException) when (stopSource.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception exception)
                    {
                        // One failing line must not end the loop; only a reader or channel fault does.
                        _logger.LogError(exception, "A console command input line could not be handled");
                    }
                }
            }
            catch (OperationCanceledException) when (stopSource.IsCancellationRequested) { }
            catch (Exception exception)
            {
                _logger.LogError(exception, "The console command handler stopped unexpectedly.");
            }
            finally
            {
                lines.Writer.TryComplete();

                lock (_lifecycleGate)
                {
                    if (ReferenceEquals(_readerThread, reader))
                    {
                        if (readerStarted)
                        {
                            readerStop.Cancel();
                        }
                        else
                        {
                            _readerThread = null;
                        }
                    }
                }
            }
        }
        finally
        {
            if (previousTreatControlCAsInput is { } previous)
            {
                try
                {
                    Console.TreatControlCAsInput = previous;
                }
                catch (IOException) { }
            }

            lock (_lifecycleGate)
            {
                _stopSource?.Dispose();
                _stopSource = null;
            }
        }
    }

    /// <inheritdoc />
    public void Stop()
    {
        lock (_lifecycleGate)
        {
            if (_stopSource is null)
            {
                _logger.LogError("Cannot stop the console command handler because it is not running.");

                return;
            }

            try
            {
                _stopSource.Cancel();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to stop the console command handler.");
            }
        }
    }

    /// <summary>
    /// Raises <see cref="CommandFailed"/> for each subscriber and isolates subscriber failures.
    /// </summary>
    ///
    /// <param name="failure">The command failure.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void EmitCommandFailed(ConsoleCommandErrorEvent failure)
    {
        EventHandler<ConsoleCommandErrorEvent>? handlers = CommandFailed;

        if (handlers is null) return;

        foreach (Delegate subscriber in handlers.GetInvocationList())
        {
            EventHandler<ConsoleCommandErrorEvent> handler = (EventHandler<ConsoleCommandErrorEvent>)subscriber;

            try
            {
                handler(this, failure);
            }
            catch (Exception subscriberException)
            {
                _logger.LogError(subscriberException, "A console command failure handler threw an exception");
            }
        }
    }

    /// <summary>
    /// Reads one console line for each request and publishes it to the input channel.
    /// </summary>
    ///
    /// <param name="writer">The channel receiving input lines.</param>
    /// <param name="requests">Signals when another line should be read.</param>
    /// <param name="cancellationToken">Stops the reader while it is waiting for another request.</param>
    ///
    /// <remarks>
    /// A blocking console read cannot be cancelled once it has started, so the reader may outlive the command loop until that
    /// read completes.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static void ReadLines(ChannelWriter<string> writer, SemaphoreSlim requests, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                requests.Wait(cancellationToken);

                if (Console.In.ReadLine() is not { } line)
                {
                    writer.TryComplete();

                    return;
                }

                if (!writer.TryWrite(line)) return;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            writer.TryComplete();
        }
        catch (Exception exception)
        {
            writer.TryComplete(exception);
        }
    }
}
