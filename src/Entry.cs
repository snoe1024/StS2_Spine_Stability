using System.Runtime.InteropServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Debug;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace StS2SpineStability;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    private const string Tag = "[StS2SpineStability]";
    private static SceneTree? tree;
    private static bool running;
    private static int started;

    public static void Initialize()
    {
        if (Interlocked.Exchange(ref started, 1) != 0) return;
        try
        {
            // Check identity first. Do not touch version-specific game APIs on other builds.
            var expected = Compatibility.Identify(OperatingSystem.IsWindows(), OperatingSystem.IsLinux(), RuntimeInformation.ProcessArchitecture,
                    System.Environment.Version.Major, typeof(ModInitializerAttribute).Module.ModuleVersionId,
                    typeof(GodotObject).Module.ModuleVersionId, typeof(Harmony).Module.ModuleVersionId);
            if (expected is null)
            {
                GD.Print($"{Tag} disabled (unverified runtime or modules)");
                return;
            }

            Subscribe(expected);
        }
        catch (Exception ex)
        {
            Disable(ex);
        }
    }

    private static void Subscribe(string expected)
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("Expected initialization on the main thread.");
        using var version = Engine.GetVersionInfo();
        if (!Compatibility.MatchesRelease(expected, ReleaseInfoManager.Instance.ReleaseInfo?.Version,
                version["string"].AsString()))
            throw new InvalidOperationException("Unverified game or engine version.");

        tree = (SceneTree)Engine.GetMainLoop();
        tree.Root.TreeExiting += Stop;
        tree.ProcessFrame += OnFrame;
    }

    private static void OnFrame()
    {
        if (tree is null) return;
        if (running)
        {
            if (!ReleaseQueue.Idle) ReleaseQueue.Pump();
            return;
        }
        try
        {
            if (NGame.Instance?.MainMenu?.IsVisibleInTree() != true) return;
            // Initializers only see earlier mods. Check the final list at the menu.
            Activate(ModManager.GetLoadedMods().Select(mod => mod.manifest?.id).OfType<string>());
        }
        catch (Exception ex)
        {
            Disable(ex);
        }
    }

    private static void Activate(IEnumerable<string> loadedIds)
    {
        if (Compatibility.LegacyPresent(loadedIds))
            throw new InvalidOperationException("Legacy trial loaded. Only one version may run.");
        ReleaseQueue.Install();
        running = true;
        GD.Print($"{Tag} active (four Spine types, {ReleaseInfoManager.Instance.ReleaseInfo?.Version})");
    }

    private static void Disable(Exception ex)
    {
        Stop();
        GD.Print($"{Tag} disabled ({ex.GetType().Name}) {ex.Message}");
    }

    private static void Stop()
    {
        if (tree is null) return;
        tree.ProcessFrame -= OnFrame;
        tree.Root.TreeExiting -= Stop;
        tree = null;
        if (!running) return;
        running = false;
        ReleaseQueue.Stop();
        GD.Print($"{Tag} stopped issued={ReleaseQueue.Issued} delivered={ReleaseQueue.Delivered} " +
                 $"stale={ReleaseQueue.Stale} failed={ReleaseQueue.Failed} idle={ReleaseQueue.Idle}");
    }
}
