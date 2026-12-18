using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Sim;
using UnityEditor;
using UnityEngine;

namespace View.Editor
{
    public static class ReleaseFrameProbe
    {
        private const int FramesPerSecond = 30;

        public static void Run()
        {
            using var motion = ChromeMotion.Stop();
            string output = BatchArguments.Value("-probeOut") ?? Path.Combine(Application.dataPath, "..", "release-frames.txt");
            var report = new StringBuilder();
            var seen = new HashSet<string>();

            try
            {
                UnitTypeTable types = StreamingContent.ReadUnitTypes();
                MatchArt art = MatchSceneBuilder.Art();

                foreach (UnitArt unit in art.Units)
                {
                    if (!unit.IsPosed || !Tower(types, unit.UnitId, out UnitType type))
                    {
                        continue;
                    }

                    var host = new GameObject("probe " + unit.UnitId);

                    try
                    {
                        var view = host.AddComponent<TowerView>();
                        view.BuildAnimated(unit.UnitId, type, unit, Quaternion.identity);
                        var sampler = view.Model.GetComponent<SimDrivenAnimator>();
                        Transform hand = WeaponSocket.FindBone(view.Model, WeaponSocket.MeleeHand);

                        report.AppendLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "row {0} {1} windup {2} backswing {3} delivery {4}",
                            unit.UnitId, type.Label, type.WindupTicks, type.BackswingTicks, type.Delivery));

                        Profile(report, seen, unit.UnitId, "windup", unit.WindupClip, TowerView.WindupSlot, sampler, view, hand);
                        Profile(report, seen, unit.UnitId, "backswing", unit.BackswingClip, TowerView.BackswingSlot, sampler, view, hand);
                    }
                    finally
                    {
                        Object.DestroyImmediate(host);
                    }
                }

                File.WriteAllText(output, report.ToString());
                Debug.Log("ReleaseFrameProbe: wrote " + output);
                EditorApplication.Exit(0);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static bool Tower(UnitTypeTable types, int id, out UnitType type)
        {
            foreach (UnitType candidate in types.Types)
            {
                if (candidate.Id == id && candidate.Delivery != Delivery.None)
                {
                    type = candidate;
                    return true;
                }
            }

            type = null;
            return false;
        }

        private static void Profile(
            StringBuilder report,
            HashSet<string> seen,
            int unitId,
            string role,
            AnimationClip clip,
            int slot,
            SimDrivenAnimator sampler,
            TowerView view,
            Transform hand)
        {
            int frames = Mathf.RoundToInt(clip.length * FramesPerSecond);
            var muzzle = new Vector3[frames + 1];
            var palm = new Vector3[frames + 1];

            for (int frame = 0; frame <= frames; frame++)
            {
                sampler.Pose(slot, frames == 0 ? 0f : frame / (float)frames);
                muzzle[frame] = view.transform.InverseTransformPoint(view.Muzzle);
                palm[frame] = hand != null ? view.transform.InverseTransformPoint(hand.position) : Vector3.zero;
            }

            int peakMuzzle = Peak(muzzle);
            int peakPalm = Peak(palm);

            report.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "  {0} {1} length {2:0.000}s frames {3} muzzle-peak {4} hand-peak {5}{6}",
                role, clip.name, clip.length, frames, peakMuzzle, peakPalm,
                seen.Add(clip.name) ? string.Empty : " (seen)"));
            report.Append("    muzzle speed:");
            Speeds(report, muzzle);
            report.Append("    muzzle z/y:");

            for (int frame = 0; frame <= frames; frame++)
            {
                report.Append(string.Format(CultureInfo.InvariantCulture, " {0:0.00}/{1:0.00}", muzzle[frame].z, muzzle[frame].y));
            }

            report.AppendLine();
            report.Append("    hand speed:");
            Speeds(report, palm);
        }

        private static void Speeds(StringBuilder report, Vector3[] points)
        {
            for (int frame = 1; frame < points.Length; frame++)
            {
                report.Append(string.Format(
                    CultureInfo.InvariantCulture, " {0:0.0}", (points[frame] - points[frame - 1]).magnitude * FramesPerSecond));
            }

            report.AppendLine();
        }

        private static int Peak(Vector3[] points)
        {
            int best = 0;
            float fastest = -1f;

            for (int frame = 1; frame < points.Length; frame++)
            {
                float speed = (points[frame] - points[frame - 1]).sqrMagnitude;

                if (speed > fastest)
                {
                    fastest = speed;
                    best = frame;
                }
            }

            return best;
        }
    }
}
