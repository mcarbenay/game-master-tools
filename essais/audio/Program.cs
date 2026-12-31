using System.Diagnostics;
using EssaiAudio;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Components;
using SoundFlow.Providers;
using SoundFlow.Structs;

// Usage : essai-audio [--liste] [--sortie N] [musique1] [musique2]
bool listOnly = false;
int? outputIndex = null;
List<string> files = [];
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--liste")
        listOnly = true;
    else if (args[i] == "--sortie" && i + 1 < args.Length && int.TryParse(args[++i], out int index))
        outputIndex = index;
    else if (args[i].StartsWith("--"))
        return Fail($"Option inconnue ou incomplète : {args[i]}");
    else if (File.Exists(args[i]))
        files.Add(args[i]);
    else
        return Fail($"Fichier introuvable : {args[i]}");
}

using MiniAudioEngine engine = new();
engine.UpdateAudioDevicesInfo();
DeviceInfo[] devices = engine.PlaybackDevices.ToArray();

Console.WriteLine("Sorties disponibles :");
for (int i = 0; i < devices.Length; i++)
    Console.WriteLine($"  {i} : {devices[i].Name}{(devices[i].IsDefault ? "  (par défaut)" : "")}");
if (listOnly)
    return 0;
if (devices.Length == 0)
    return Fail("Aucune sortie audio trouvée.");
if (outputIndex is int wanted && (wanted < 0 || wanted >= devices.Length))
    return Fail($"La sortie {wanted} n'existe pas.");

DeviceInfo? chosen = outputIndex is int n ? devices[n] : null;
AudioFormat format = AudioFormat.DvdHq; // 48 kHz, stéréo, 32 bits flottants
using AudioPlaybackDevice device = engine.InitializePlaybackDevice(chosen, format);
device.Start();

// Marge pour superposer deux musiques et deux effets sans saturer.
device.MasterMixer.Volume = 0.7f;

Stopwatch clock = Stopwatch.StartNew();
TimeSpan cpuAtStart = Process.GetCurrentProcess().TotalProcessorTime;

Step("Musique 1 en boucle, fondu d'entrée de 3 s");
(SoundPlayer first, FadeModifier firstFade) = StartMusic(OpenMusic(0, () => TestSounds.Chord(220, 277, 330)));
firstFade.FadeTo(1f, TimeSpan.FromSeconds(3));
Thread.Sleep(10_000);

Step("Fondu enchaîné de 4 s vers la musique 2");
(SoundPlayer second, FadeModifier secondFade) = StartMusic(OpenMusic(1, () => TestSounds.Chord(196, 233, 294)));
firstFade.FadeTo(0f, TimeSpan.FromSeconds(4));
secondFade.FadeTo(1f, TimeSpan.FromSeconds(4));
Thread.Sleep(5_000);
device.MasterMixer.RemoveComponent(first);
first.Dispose();

Step("Tonnerre, puis cloche par-dessus");
SoundPlayer thunder = PlayEffect(TestSounds.Thunder());
Thread.Sleep(600);
SoundPlayer bell = PlayEffect(TestSounds.Bell());
Thread.Sleep(4_000);

Step("Fondu de sortie de 3 s");
secondFade.FadeTo(0f, TimeSpan.FromSeconds(3));
Thread.Sleep(3_500);

Process process = Process.GetCurrentProcess();
double cpu = (process.TotalProcessorTime - cpuAtStart).TotalSeconds / clock.Elapsed.TotalSeconds * 100;
device.Stop();
foreach (SoundPlayer player in new[] { second, thunder, bell })
    player.Dispose();

Console.WriteLine();
Console.WriteLine($"Terminé. Charge moyenne : {cpu:F1} % d'un cœur ; mémoire : {process.WorkingSet64 / 1024 / 1024} Mo.");
return 0;

Stream OpenMusic(int index, Func<byte[]> fallback) =>
    index < files.Count ? File.OpenRead(files[index]) : new MemoryStream(fallback());

(SoundPlayer, FadeModifier) StartMusic(Stream stream)
{
    StreamDataProvider source;
    try
    {
        source = new StreamDataProvider(engine, format, stream);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"Musique illisible. Cet essai accepte WAV, MP3 et FLAC. ({exception.Message})");
        Environment.Exit(1);
        throw;
    }

    SoundPlayer player = new(engine, format, source) { IsLooping = true };
    FadeModifier fade = new(format.SampleRate, 0f);
    player.AddModifier(fade);
    device.MasterMixer.AddComponent(player);
    player.Play();
    return (player, fade);
}

SoundPlayer PlayEffect(byte[] wav)
{
    SoundPlayer player = new(engine, format, new StreamDataProvider(engine, format, new MemoryStream(wav)));
    device.MasterMixer.AddComponent(player);
    player.Play();
    return player;
}

void Step(string text) => Console.WriteLine($"[{clock.Elapsed.TotalSeconds,5:F1} s] {text}");

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}
