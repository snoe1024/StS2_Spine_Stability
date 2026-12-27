using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using Env = System.Environment;

namespace StS2SpineStability;

internal static class ReleaseQueue
{
    internal const string Owner = "sts2spinestability.main-thread-disposal";
    private static readonly ConditionalWeakTable<GodotObject, object> Kinds = new();
    private static readonly object Target = new(), Other = new(), ExitGate = new();
    private static readonly ConcurrentQueue<GodotObject> Pending = new();
    private static volatile bool active;
    private static int mainThread, issued, delivered, failed, stale;
    internal static bool Idle => Pending.IsEmpty;
    internal static int Issued => Volatile.Read(ref issued);
    internal static int Delivered => delivered;
    internal static int Stale => stale;
    internal static int Failed => Volatile.Read(ref failed);

    internal static void Install()
    {
        if (active || !Idle || Harmony.HasAnyPatches(Owner))
            throw new InvalidOperationException("Already installed.");
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("Expected the game thread.");

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var conversion = typeof(GodotObject).Assembly.GetType("Godot.NativeInterop.InteropUtils")?
            .GetMethod("UnmanagedGetManaged", flags | BindingFlags.Static, [typeof(nint)]);
        var disposal = typeof(GodotObject).GetMethod("Dispose", flags | BindingFlags.Instance, [typeof(bool)]);
        if (conversion?.ReturnType != typeof(GodotObject) || disposal?.ReturnType != typeof(void) ||
            !disposal.IsVirtual)
            throw new InvalidOperationException("Unsupported managed entry points.");

        foreach (var method in new[] { conversion, disposal })
            if (Harmony.GetPatchInfo(method)?.Owners.Count > 0)
                throw new InvalidOperationException("Another patch owns " + method.Name);

        mainThread = Env.CurrentManagedThreadId;
        var patch = new Harmony(Owner);
        try
        {
            patch.Patch(conversion, postfix: new HarmonyMethod(typeof(ReleaseQueue), nameof(Recognize)));
            patch.Patch(disposal, prefix: new HarmonyMethod(typeof(ReleaseQueue), nameof(BeforeRelease))
                { priority = Priority.First });
            active = true;
        }
        catch
        {
            // A partial install must not capture finalizers. Leave other owners alone.
            patch.UnpatchAll(Owner);
            throw;
        }
    }

    private static void Recognize(GodotObject? __result)
    {
        if (!active || Env.CurrentManagedThreadId != mainThread ||
            __result?.GetType() != typeof(RefCounted) || __result.NativeInstance == 0 ||
            Kinds.TryGetValue(__result, out _)) return;

        // Ask for the native class only during a live conversion on the game thread.
        // Weak keys also cache negative results, without keeping the wrappers alive.
        try
        {
            Kinds.TryAdd(__result, Compatibility.Target(__result.GetClass()) ? Target : Other);
        }
        catch (Exception)
        {
            // Do not interfere with the original conversion when identification fails.
            Interlocked.Increment(ref failed);
        }
    }

    private static bool BeforeRelease(GodotObject __instance, bool __0)
    {
        // __0 is disposing. Explicit Dispose(true) always follows the original path.
        if (__0 || !active || Env.CurrentManagedThreadId == mainThread ||
            __instance.GetType() != typeof(RefCounted)) return true;

        // Managed operations only. The queue takes ownership before we skip the original.
        try
        {
            if (!Kinds.TryGetValue(__instance, out var tag) || !ReferenceEquals(tag, Target)) return true;
            lock (ExitGate)
            {
                if (!active) return true;
                Pending.Enqueue(__instance);
                Interlocked.Increment(ref issued);
            }
            return false;
        }
        catch (Exception)
        {
            Interlocked.Increment(ref failed);
            return true;
        }
    }

    internal static void Pump()
    {
        if (Env.CurrentManagedThreadId != mainThread)
            throw new InvalidOperationException("Release must run on the game thread.");

        while (Pending.TryDequeue(out var item))
        {
            if (item.NativeInstance == 0)
            {
                stale++;
                continue;
            }

            // A partially completed Dispose is not safe to retry. Keep draining other items.
            try
            {
                item.Dispose();
                if (item.NativeInstance == 0) delivered++;
                else Interlocked.Increment(ref failed);
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref failed);
                GD.PushError($"[StS2SpineStability] Disposal failed ({ex.GetType().Name}).");
            }
        }
    }

    internal static void Stop()
    {
        // A concurrent finalizer may enqueue during the drain. Close admission only
        // after checking the empty queue under the same gate as the producer.
        // No engine calls while holding this lock. Leave both hooks inert on exit.
        while (true)
        {
            Pump();
            lock (ExitGate)
            {
                if (!Pending.IsEmpty) continue;
                active = false;
                return;
            }
        }
    }
}
