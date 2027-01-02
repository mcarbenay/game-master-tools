using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using GameMaster.Server.Table;

namespace GameMaster.Server.Extras;

/// <summary>A game server started by the table. Nothing but this machine can reach it.</summary>
public sealed class ExtraProcess : IDisposable
{
    /// <summary>A Raspberry Pi reads a whole program from its disk the first time.</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(40);

    private readonly Process _process;

    private ExtraProcess(Process process, string folder, Uri address) => (_process, Folder, Address) = (process, folder, address);

    public string Folder { get; }
    public Uri Address { get; }
    public bool Alive => !_process.HasExited;

    /// <summary>Returns once it answers.</summary>
    public static async Task<ExtraProcess> StartAsync(
        string folder, ExtraManifest manifest, HttpClient http, ILogger logger, CancellationToken cancellation)
    {
        string program = Path.Combine(folder, manifest.Run);
        int port = FreePort();
        Uri address = new($"http://127.0.0.1:{port}/");
        ProcessStartInfo start = new(program) { WorkingDirectory = folder, UseShellExecute = false };
        start.Environment["PORT"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["ASPNETCORE_URLS"] = $"http://127.0.0.1:{port}";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";

        ExtraProcess? started = null;
        try
        {
            // A zip file made on Windows does not say what is a program.
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(program, File.GetUnixFileMode(program) | UnixFileMode.UserExecute);
            started = new ExtraProcess(Process.Start(start)!, folder, address);
            long begun = Stopwatch.GetTimestamp();
            while (started.Alive && Stopwatch.GetElapsedTime(begun) < StartTimeout)
            {
                if (await AnswersAsync(http, address, cancellation))
                    return started;
                await Task.Delay(200, cancellation);
            }
            logger.LogWarning("Le serveur de jeu {Id} ne répond pas.", manifest.Id);
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Le serveur de jeu {Id} ne démarre pas : {Reason}", manifest.Id, exception.Message);
        }
        catch
        {
            started?.Dispose();
            throw;
        }
        started?.Dispose();
        throw new CampaignException(Texts.Say($"Ce programme de jeux ne démarre pas sur la table."));
    }

    public void Dispose()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(TimeSpan.FromSeconds(5));
        }
        catch (InvalidOperationException)
        {
            // Already gone.
        }
        _process.Dispose();
    }

    private static async Task<bool> AnswersAsync(HttpClient http, Uri address, CancellationToken cancellation)
    {
        try
        {
            using HttpResponseMessage answer = await http.GetAsync(new Uri(address, ExtraManifest.FileName), cancellation);
            return answer.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            return false;
        }
    }

    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
