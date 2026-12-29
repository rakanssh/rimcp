using System;
using System.Collections.Generic;
using System.Linq;

namespace RiMCP.Watch
{
    // An alert as the readout shows it in one check: Key is the same alert across its showings.
    internal sealed class AlertObs
    {
        public string Key;
        public string Type;
        public string Label;
        // AlertPriority as a number: 0 Medium, 1 High, 2 Critical.
        public int Priority;
        public HashSet<string> Culprits = new HashSet<string>();
        public object Source;
    }

    internal sealed class AlertLine
    {
        // appeared, cleared, flapping, steady, escalated, deescalated, moved
        public string Event;
        public AlertObs Alert;
        public AlertObs From;
        public int Tick;
        public int Appearances;
        public int SpanTicks;
        // Showings too short to write (under the hold) since the last line for this alert.
        public int Brief;
        public int ShowedTicks = -1;
        public bool Raw;
    }

    // Turns the readout's raw adds and removals into the lines a reader wants:
    // - hold: an alert is written as appeared only once it has shown for holdTicks without a break
    //   (critical ones at once when criticalBypass), and one never written is never written as
    //   cleared;
    // - gap: one that clears and comes back within gapTicks is written once as flapping, then not
    //   again until it has stayed one way for the gap (steady, or cleared with the count and span);
    // - pairing: one that clears while another for the same culprits appears, within pairFrames
    //   frames either way (the readout rechecks alerts on different frames), is one line,
    //   escalated or deescalated by priority, or moved;
    // - raw writes every add and removal as it happens, as before.
    internal sealed class AlertFilter
    {
        public int HoldTicks;
        public int GapTicks;
        public bool CriticalBypass = true;
        public bool Raw;
        public int PairFrames = 30;

        private sealed class Track
        {
            public AlertObs Last;
            public bool Showing;
            public int Since;
            public int SinceFrame;
            // What the reader was last told: none, showing or cleared, and when.
            public string Written = "none";
            public int WrittenTick;
            public int Brief;
            public bool Flapping;
            public int FlapStart;
            public int FlapCount;
            public int LastChange;
            public int ClearFrame = -1;
            public int ClearTick;
        }

        private readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();

        // Whether the reader has been told this alert is showing, so its changes are worth a line.
        public bool Told(string key)
        {
            Track track;
            return Raw || tracks.TryGetValue(key, out track) && track.Written == "showing" && !track.Flapping;
        }

        public List<AlertLine> Step(int tick, int frame, IList<AlertObs> showing)
        {
            List<AlertLine> lines = new List<AlertLine>();
            Dictionary<string, AlertObs> now = new Dictionary<string, AlertObs>();
            foreach (AlertObs obs in showing)
            {
                now[obs.Key] = obs;
            }
            List<Track> cleared = new List<Track>();
            foreach (KeyValuePair<string, Track> pair in tracks)
            {
                if (pair.Value.Showing && !now.ContainsKey(pair.Key))
                {
                    cleared.Add(pair.Value);
                }
            }
            List<Track> appeared = new List<Track>();
            foreach (AlertObs obs in showing)
            {
                Track track;
                if (!tracks.TryGetValue(obs.Key, out track))
                {
                    track = new Track();
                    tracks[obs.Key] = track;
                }
                bool fresh = !track.Showing;
                track.Last = obs;
                if (fresh)
                {
                    track.Showing = true;
                    track.Since = tick;
                    track.SinceFrame = frame;
                    track.LastChange = tick;
                    appeared.Add(track);
                }
            }

            foreach (Track track in cleared)
            {
                track.Showing = false;
                track.LastChange = tick;
                if (Raw)
                {
                    lines.Add(new AlertLine { Event = "cleared", Alert = track.Last, Tick = tick, ShowedTicks = tick - track.Since, Raw = true });
                    continue;
                }
                if (track.Written != "showing")
                {
                    if (!track.Flapping)
                    {
                        track.Brief++;
                    }
                    continue;
                }
                if (track.Flapping)
                {
                    continue;
                }
                // A written alert gone: wait a moment for one it moved to.
                Track to = tracks.Values.FirstOrDefault(other => other != track && other.Showing && other.Written != "showing" && frame - other.SinceFrame <= PairFrames && Overlaps(track.Last, other.Last));
                if (to != null)
                {
                    lines.Add(Moved(track, to, tick));
                    continue;
                }
                track.ClearFrame = frame;
                track.ClearTick = tick;
            }

            foreach (Track track in appeared)
            {
                if (Raw)
                {
                    lines.Add(new AlertLine { Event = "appeared", Alert = track.Last, Tick = tick, Raw = true });
                    continue;
                }
                if (track.ClearFrame >= 0)
                {
                    // Gone and back within moments: a flicker of a written alert.
                    track.ClearFrame = -1;
                    StartFlapping(track, lines, tick, track.ClearTick);
                    continue;
                }
                Track from = tracks.Values.FirstOrDefault(other => other != track && other.ClearFrame >= 0 && Overlaps(other.Last, track.Last));
                if (from != null)
                {
                    from.ClearFrame = -1;
                    lines.Add(Moved(from, track, tick));
                    continue;
                }
                if (track.Flapping)
                {
                    track.FlapCount++;
                    continue;
                }
                if (track.Written == "cleared" && GapTicks > 0 && tick - track.WrittenTick <= GapTicks)
                {
                    StartFlapping(track, lines, tick, track.WrittenTick);
                }
            }

            foreach (Track track in tracks.Values)
            {
                if (Raw)
                {
                    continue;
                }
                if (track.ClearFrame >= 0 && frame - track.ClearFrame > PairFrames)
                {
                    track.ClearFrame = -1;
                    lines.Add(new AlertLine { Event = "cleared", Alert = track.Last, Tick = track.ClearTick, ShowedTicks = track.ClearTick - track.Since });
                    track.Written = "cleared";
                    track.WrittenTick = track.ClearTick;
                    continue;
                }
                if (track.Flapping)
                {
                    if (tick - track.LastChange >= GapTicks)
                    {
                        track.Flapping = false;
                        lines.Add(new AlertLine { Event = track.Showing ? "steady" : "cleared", Alert = track.Last, Tick = tick, Appearances = track.FlapCount, SpanTicks = track.LastChange - track.FlapStart });
                        track.Written = track.Showing ? "showing" : "cleared";
                        track.WrittenTick = track.LastChange;
                    }
                    continue;
                }
                if (track.Showing && track.Written != "showing" && track.ClearFrame < 0
                    && (tick - track.Since >= HoldTicks || CriticalBypass && track.Last.Priority >= 2))
                {
                    // Held back a moment more (critical ones too) while one for the same culprits that
                    // the reader was told of could still clear: the game moves a pawn from minor to
                    // major break risk on different frames.
                    if (frame - track.SinceFrame <= PairFrames && tracks.Values.Any(other => other != track && other.Showing && other.Written == "showing" && Overlaps(other.Last, track.Last)))
                    {
                        continue;
                    }
                    lines.Add(new AlertLine { Event = "appeared", Alert = track.Last, Tick = tick, Brief = track.Brief });
                    track.Brief = 0;
                    track.Written = "showing";
                    track.WrittenTick = tick;
                }
            }
            return lines;
        }

        private void StartFlapping(Track track, List<AlertLine> lines, int tick, int start)
        {
            track.Flapping = true;
            track.FlapStart = start;
            track.FlapCount = 2;
            lines.Add(new AlertLine { Event = "flapping", Alert = track.Last, Tick = tick, Appearances = 2, SpanTicks = tick - start });
        }

        private AlertLine Moved(Track from, Track to, int tick)
        {
            from.Written = "cleared";
            from.WrittenTick = tick;
            to.Written = "showing";
            to.WrittenTick = tick;
            to.Brief = 0;
            int change = Math.Sign(to.Last.Priority - from.Last.Priority);
            return new AlertLine { Event = change > 0 ? "escalated" : change < 0 ? "deescalated" : "moved", Alert = to.Last, From = from.Last, Tick = tick };
        }

        private static bool Overlaps(AlertObs a, AlertObs b)
        {
            return a != null && b != null && a.Culprits.Count > 0 && a.Culprits.Overlaps(b.Culprits);
        }
    }
}
