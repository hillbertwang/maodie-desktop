using System;
using System.Drawing;

namespace MaodieDesktop
{
    internal static class BehaviorTests
    {
        private static void Expect(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
        }

        private static int Frame(Behavior behavior, long time, bool random)
        {
            return behavior.FrameAt(time, random, 35, 85, null, 0, null);
        }

        private static void Main()
        {
            Behavior manual = new Behavior(new Random(12), 0, 35, 85);
            manual.Play(ActionId.Hiss, 10, 35, 85, true);
            Expect(Frame(manual, 10, false) == 42, "Click anticipation");
            Expect(Frame(manual, 55, false) == 43, "Click hits peak in 45 ms");
            manual.Play(ActionId.Hiss, 120, 35, 85, true);
            Expect(Frame(manual, 120, false) == 42, "Second click restarts");
            Expect(Frame(manual, 165, false) == 43, "Second click hits peak without waiting for first");
            Expect(Frame(manual, 700, false) == 0, "Click animation returns to idle");

            Behavior automatic = new Behavior(new Random(4), 0, 35, 85);
            long deadline = automatic.NextHiss;
            Expect(deadline >= 35000 && deadline <= 85000, "Production jitter range");
            Expect(Frame(automatic, deadline - 1, true) < 6, "Stay idle before deadline");
            Expect(Frame(automatic, deadline, false) < 6, "No auto hiss with chance disabled");
            Expect(Frame(automatic, deadline, true) == 40, "Auto hiss starts at full wind-up");
            Expect(Frame(automatic, deadline + 420, true) == 43, "Auto hiss uses full choreography");
            Expect(automatic.NextHiss - deadline >= 35000, "Schedule a fresh interval after play");

            Expect(automatic.FrameAt(deadline + 480, true, 35, 85, ActionId.RunLeft, deadline + 480, 0) == 16,
                "Drag overrides action and gaze");
            Expect(automatic.FrameAt(deadline + 480, true, 35, 85, ActionId.RunRight, deadline + 480, 0) == 8,
                "Right drag uses matching row");
            for (int i = 0; i < 16; i++)
            {
                double angle = i * Math.PI / 8;
                Point cursor = new Point((int)(100 * Math.Sin(angle)), (int)(-100 * Math.Cos(angle)));
                Expect(Behavior.LookDirection(cursor, Point.Empty, 10, 200) == i, "Look sector " + i);
            }
            Expect(!Behavior.LookDirection(Point.Empty, Point.Empty, 10, 200).HasValue, "Pointer center");
            Expect(!Behavior.LookDirection(new Point(201, 0), Point.Empty, 10, 200).HasValue, "Pointer out of range");
            foreach (Clip clip in Clip.All)
                Expect(clip.FrameAt(0) / 8 == clip.Row && clip.FrameAt(clip.Duration - 1) / 8 == clip.Row,
                    "Clip boundary for row " + clip.Row);
            Console.WriteLine("Passed: successive clicks, random production intervals, complete auto-hiss, drag priority, all 16 gaze directions, and all 9 animation timelines.");
        }
    }
}
