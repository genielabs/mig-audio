using System.Reflection;
using MIG;
using MIG.Interfaces.Audio;
using NUnit.Framework;

namespace MIG.Audio.Tests;

public class AudioStaticModulesTests
{
    [TestCase(typeof(VoiceSynthesizer))]
    [TestCase(typeof(VoiceRecognizer))]
    public void ArbitraryAddressEventsKeepTheirPayloadWithoutCreatingModules(Type type)
    {
        var instance = (MigInterface)Activator.CreateInstance(type)!;
        var received = new List<InterfacePropertyChangedEventArgs>();
        int changes = 0;
        instance.InterfacePropertyChanged += (_, args) => received.Add(args);
        instance.InterfaceModulesChanged += (_, _) => changes++;
        var emit = type.GetMethod("OnInterfacePropertyChanged", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var domain = instance.GetDomain();
        var trigger = type == typeof(VoiceSynthesizer) ? "Voice.Synthesized" : "Voice.Recognized";
        foreach (var address in new[] { "0", "chat-a", "ui-a", "automation", "chat-b" })
        {
            emit.Invoke(instance, new object[] { domain, address, "Result", "Voice.Text", "hello" });
            emit.Invoke(instance, new object[] { domain, address, "Trigger", trigger, "0.1" });
            Assert.That(instance.GetModules().Select(m => m.Address), Is.EquivalentTo(new[] { "0", "service" }));
            Assert.That(received[^2].EventData.Domain, Is.EqualTo(domain));
            Assert.That(received[^2].EventData.Source, Is.EqualTo(address));
            Assert.That(received[^2].EventData.Property, Is.EqualTo("Voice.Text"));
            Assert.That(received[^2].EventData.Value, Is.EqualTo("hello"));
            Assert.That(received[^1].EventData.Source, Is.EqualTo(address));
            Assert.That(received[^1].EventData.Property, Is.EqualTo(trigger));
        }
        Assert.That(changes, Is.Zero);
    }

    [TestCase(typeof(VoiceSynthesizer))]
    [TestCase(typeof(VoiceRecognizer))]
    public void RequestsAndInitializationFailuresNeverRegisterAddressesOrChangeDefaults(Type type)
    {
        var instance = (MigInterface)Activator.CreateInstance(type)!;
        var domain = instance.GetDomain();
        int changes = 0;
        instance.InterfaceModulesChanged += (_, _) => changes++;
        // Stop at the first engine event, before any download/native initialization.
        instance.InterfacePropertyChanged += (_, _) => throw new InvalidOperationException("Native-free test boundary");
        var defaults = instance.Options.Select(o => (o.Name, o.Value)).ToArray();
        foreach (var address in new[] { "chat-a", "ui-a", "automation", "chat-b" })
        {
            object data = type == typeof(VoiceSynthesizer) ? "hello" : new byte[32000];
            var command = type == typeof(VoiceSynthesizer) ? "Voice.Synthesize/1.2/nonexistent-test-voice" : "Voice.Transcribe/it/base";
            var response = instance.InterfaceControl(new MigInterfaceCommand($"{domain}/{address}/{command}", data));
            Assert.That(response, Is.TypeOf<ResponseStatus>());
            Assert.That(((ResponseStatus)response).Status, Is.EqualTo(Status.Error));
            Assert.That(instance.GetModules().Select(m => m.Address), Is.EquivalentTo(new[] { "0", "service" }));
        }
        Assert.That(instance.Options.Select(o => (o.Name, o.Value)), Is.EqualTo(defaults));
        Assert.That(changes, Is.Zero);
        Assert.That(instance.IsConnected, Is.False);
    }
}
