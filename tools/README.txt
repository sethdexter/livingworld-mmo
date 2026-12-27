Tools for opening the Living World prototype in the Godot editor
=================================================================

Put here on 24 December 2026 so that prototype\open-in-godot.cmd can open the
project. Nothing was installed into Windows: no installer was run, and the
PATH and the registry are as they were. To remove these tools, delete this
folder. When you use the editor, Godot and .NET keep their usual settings and
package caches in your Windows user folder (AppData\Roaming\Godot,
AppData\Roaming\NuGet and .nuget), as they do on any PC.

Godot_v4.7.2-stable_mono_win64\
    The Godot 4.7.2 .NET editor, from the official release at
    https://github.com/godotengine/godot/releases/tag/4.7.2-stable
    File Godot_v4.7.2-stable_mono_win64.zip, 116,582,061 bytes. Its SHA-512
    matched the release's own SHA512-SUMS.txt:
    79229fd112b0c9cbeab82363a4ef7be18ea70f1caf86bf912789335b136fbe7e
    01db0053a33461438c5da1c680c17bbb10040bd09bedc51221cd4423d0367757

dotnet\
    The .NET SDK 10.0.405 for Windows x64 (runtime 10.0.16), Microsoft's own
    build. Microsoft's download site could not be reached from where this was
    prepared, so the files were taken from Microsoft's official container
    image mcr.microsoft.com/dotnet/sdk:10.0-nanoserver-ltsc2022 (built on
    10 December 2026, manifest sha256:0d319a49fd6db9d4ddffd4765385fb5b207584b5c2def19e075d1e3e487c219d).
    That image is made from dotnet-sdk-10.0.405-win-x64.zip, checked by
    Microsoft against its published SHA-512. Its three .NET layers were each
    checked against the image's own SHA-256 digests:
      sha256:b43b1e109149c0f7dbb5d5af173f1b599cc5e8bcde3d334ea1b1f507a69ec86f  (dotnet.exe, host, runtime)
      sha256:c24aa2b9d885588a42231e0f184959ea913d62756a57903d6c6370e3b2906e26  (ASP.NET Core runtime)
      sha256:f7660dd386663576aefeb9b21fcbdb0f981ef5e9e8bcab2dcb425bd8e88b58f4  (SDK, packs, templates, desktop runtime)
    and repacked as dotnet-10.0.405-win-x64.zip (296,687,959 bytes, SHA-256
    8c5a6d9b159aed32236b26c7f6c43a11a8cbcc2a67a7e58bd578e4c95e0ebd4a).
    If you would rather have the usual system-wide install, run
        winget install Microsoft.DotNet.SDK.10
    and delete this dotnet folder: the launcher then uses the installed one.

check\
    A small test that the SDK works on this PC: it compiles the simulation
    library from prototype\src with the SDK's own compiler.

The two zip files beside this note are what the folders were unpacked from.
The parts folder held the pieces they were sent in and can be deleted.
