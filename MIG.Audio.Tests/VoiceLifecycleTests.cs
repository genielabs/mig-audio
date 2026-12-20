using System.Text;
using MIG;
using MIG.Interfaces.Audio;
using NUnit.Framework;

namespace MIG.Audio.Tests;

public class VoiceLifecycleTests
{
    [Test, Explicit("Requires the installed Paola and Alba Piper models in data/models/tts")]
    [NonParallelizable]
    public void RepeatedSynthesisSurvivesCollectionAndVoiceChanges()
    {
        const string italian = "it_IT-paola-medium";
        const string english = "en_GB-alba-medium";
        var synth = new VoiceSynthesizer();
        try
        {
            foreach (var voice in new[] { italian, italian, english, english, italian })
            {
                var text = voice == italian ? "Benvenuti a Radio Vulkan. È già lunedì!" : "Welcome to Radio Vulkan. Today's headlines.";
                var request = new MigInterfaceCommand($"Audio.VoiceSynthesizer/test/Voice.Synthesize/1/{voice}/0",
                    Encoding.UTF8.GetBytes(text));
                var response = synth.InterfaceControl(request);
                Assert.That(response, Is.TypeOf<byte[]>(), voice);
                var wav = (byte[])response;
                Collect();
                Assert.That(wav.Length, Is.GreaterThan(44));
                Assert.That(wav.Skip(44).Any(b => b != 0), Is.True, "Silent PCM for " + voice);
                Assert.That(Encoding.ASCII.GetString(wav, 0, 4), Is.EqualTo("RIFF"));
                Assert.That(Encoding.ASCII.GetString(wav, 8, 4), Is.EqualTo("WAVE"));
                Assert.That(BitConverter.ToInt32(wav, 4), Is.EqualTo(wav.Length - 8));
            }
        }
        finally
        {
            synth.Disconnect();
            Collect();
        }
    }

    private static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
