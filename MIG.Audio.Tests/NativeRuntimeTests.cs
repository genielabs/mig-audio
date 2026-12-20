using System.Runtime.InteropServices;
using MIG.Interfaces.Audio;
using NUnit.Framework;
using Whisper.net;
using Whisper.net.LibraryLoader;

public class NativeRuntimeTests
{
    [Test, Explicit("Loads the native Whisper runtime for the lifetime of the test process")]
    [NonParallelizable]
    public void WhisperCanLoadWithAutomaticBackendSelection()
    {
        RuntimeOptions.RuntimeLibraryOrder = VoiceRecognizer.GetRuntimeOrder(true);
        Assert.That(WhisperFactory.GetRuntimeInfo(), Is.Not.Empty);
        Assert.That(WhisperFactory.GetSupportedLanguages(), Does.Contain("it"));
    }

    [Test]
    public void RejectsLibraryWithoutSherpaExportsBeforeCreatingTts()
    {
        var library = NativeLibrary.Load(OperatingSystem.IsWindows() ? "kernel32.dll" : OperatingSystem.IsLinux() ? "libc.so.6" : "/usr/lib/libSystem.B.dylib");
        try { Assert.Throws<EntryPointNotFoundException>(() => AudioNativeRuntime.Validate(library)); }
        finally { NativeLibrary.Free(library); }
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
