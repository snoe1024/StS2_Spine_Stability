// SPDX-License-Identifier: MIT
// Copyright (c) 2026 StS2 Spine Stability contributors
using System;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;

namespace SpinePlaybackExperiment;

// Source-only workload for a private headless test host. No mod entry point or patches.
// The caller owns the scene, two distinct sprites, shared skeleton data and stderr monitor.
// Use fresh sprites and one call per process. Start with a 240-tick smoke check.
public static class TwinPlayback
{
    public enum Case { Ironclad, IroncladExtended, AxeBotWithEventNames }

    public readonly record struct Result(int Ticks, int Triggers, int Events, int Gen0Collections,
        bool BeforeA, bool BeforeB, bool AfterA, bool AfterB);

    public static Result Run(Node2D first, Node2D second, Func<bool> errorSeen,
        int limit = 240, Case scenario = Case.Ironclad)
    {
        ArgumentNullException.ThrowIfNull(errorSeen);
        if (!Enum.IsDefined(scenario)) throw new ArgumentOutOfRangeException(nameof(scenario));
        int maximum = scenario == Case.Ironclad ? 36_000 : 120_000;
        if (limit < 1 || limit > maximum) throw new ArgumentOutOfRangeException(nameof(limit));
        if (!DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase) ||
            OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("Use an isolated headless host on the main thread.");
        if (first.GetInstanceId() == second.GetInstanceId() ||
            first.GetClass() != "SpineSprite" || second.GetClass() != "SpineSprite")
            throw new ArgumentException("Supply two distinct SpineSprite nodes.");

        using var dataA = first.Get("skeleton_data_res");
        using var dataB = second.Get("skeleton_data_res");
        using var modeA = first.Get("update_mode");
        using var modeB = second.Get("update_mode");
        if (dataA.AsGodotObject() is not { } data || data != dataB.AsGodotObject() ||
            modeA.AsInt32() != 2 || modeB.AsInt32() != 2)
            throw new ArgumentException("Both sprites must use the same data and manual updates.");

        void Check()
        {
            if (errorSeen()) throw new InvalidOperationException("Stop on the first new engine error.");
        }

        void Settle()
        {
            for (int pass = 0; pass < 3; pass++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            Check();
        }

        // Only the secondary AxeBot case adds a consumer. No rendering or custom effects.
        int events = 0;
        void ReadEvent(GodotObject sprite, GodotObject state, GodotObject entry, GodotObject item)
        {
            var name = new MegaEvent(item).GetData().GetEventName();
            if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("Empty event name.");
            events++;
        }

        CreatureAnimator Create(Node2D sprite)
        {
            using var value = Variant.From(sprite);
            var view = new MegaSprite(value);
            if (scenario == Case.AxeBotWithEventNames &&
                view.ConnectAnimationEvent(Callable.From<GodotObject, GodotObject, GodotObject, GodotObject>(
                    ReadEvent)) != Error.Ok)
                throw new InvalidOperationException("Could not connect the event reader.");
            var idle = new AnimState("idle_loop", true);
            var animator = new CreatureAnimator(idle, view);
            animator.AddAnyState("Attack", new AnimState("attack") { NextState = idle });
            animator.AddAnyState("Hit", new AnimState("hurt") { NextState = idle });
            animator.AddAnyState("Idle", idle);
            return animator;
        }

        Check();
        var a = Create(first);
        var b = Create(second);
        using var step = new StringName("update_skeleton");
        using var signal = new StringName("_internal_spine_objects_invalidated");
        using var dt = Variant.From(1.0 / 60.0);
        int triggers = 0;
        void Advance(CreatureAnimator animator, Node2D sprite, int tick)
        {
            switch (tick % 240)
            {
                case 12: case 132: animator.SetTrigger("Attack"); triggers++; break;
                case 52: animator.SetTrigger("Hit"); triggers++; break;
                case 90: animator.SetTrigger("Idle"); triggers++; break;
            }
            using var result = sprite.Call(step, dt);
        }

        int payload = scenario == Case.Ironclad ? 21_680 : 23_200;
        Settle();
        bool preA = first.HasConnections(signal), preB = second.HasConnections(signal);
        int start = GC.CollectionCount(0);
        for (int n = 0; n < limit; n++)
        {
            if (n % 32 == 0) Check();
            Advance(a, first, n);
            Advance(b, second, n - 6);
            GC.KeepAlive(new byte[payload]);
        }
        int collections = GC.CollectionCount(0) - start;
        Check();
        Settle();
        var outcome = new Result(limit, triggers, events, collections, preA, preB,
            first.HasConnections(signal), second.HasConnections(signal));
        GC.KeepAlive(a);
        GC.KeepAlive(b);
        GC.KeepAlive(data);
        Check();
        return outcome;
    }
}
