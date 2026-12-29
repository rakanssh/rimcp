using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RiMCP.Read;
using RiMCP.Util;
using Verse;

namespace RiMCP.Watch
{
    // Fired watches and lifecycle lines, one JSON object per line, appended to one file the mod owns
    // (never a path a caller gives) and kept in memory for list_watch_events. Lines are made on the
    // main thread and written by one background thread. Lines a write fails on are kept and tried
    // again (up to RetryKept, oldest dropped first); the failure is logged once and never reaches
    // the game.
    internal static class WatchLog
    {
        public const string FileName = "watch-events.jsonl";
        public const string StatusName = "watch-status.json";
        public const long MaxBytes = 1024 * 1024;
        public const int Kept = 500;
        public const int RetryKept = 5000;

        // Identifies this run of the game, so a cursor from an earlier run is known as stale.
        public static readonly string Session = Guid.NewGuid().ToString("N").Substring(0, 12);

        private static readonly object gate = new object();
        private static readonly LinkedList<KeyValuePair<long, Dictionary<string, object>>> recent = new LinkedList<KeyValuePair<long, Dictionary<string, object>>>();
        private static readonly ConcurrentQueue<string> pending = new ConcurrentQueue<string>();
        private static readonly AutoResetEvent wake = new AutoResetEvent(false);
        private static Thread writer;
        private static long seq;
        private static string folder;
        private static bool failed;
        private static string status;
        // Lines taken from pending but not yet written; only the writer thread touches it.
        private static readonly List<string> unwritten = new List<string>();
        private static int droppedUnwritten;

        public static long Seq
        {
            get { lock (gate) { return seq; } }
        }

        // The folder under the game's own save-data folder, fixed; created on first use.
        public static string Folder
        {
            get
            {
                if (folder == null)
                {
                    try
                    {
                        folder = Path.Combine(GenFilePaths.SaveDataFolderPath, "RiMCP");
                    }
                    catch (Exception)
                    {
                        folder = "";
                    }
                }
                return folder;
            }
        }

        // For the regression harness: write somewhere else than the game's save-data folder.
        internal static void UseFolder(string path)
        {
            folder = path;
        }

        public static string FilePath
        {
            get { return Folder.Length == 0 ? null : Path.Combine(Folder, FileName); }
        }

        public static string StatusPath
        {
            get { return Folder.Length == 0 ? null : Path.Combine(Folder, StatusName); }
        }

        public static long Write(string type, Dictionary<string, object> fields)
        {
            Dictionary<string, object> line = new Dictionary<string, object>();
            long number;
            lock (gate)
            {
                number = ++seq;
                line["seq"] = number;
                line["session"] = Session;
                line["type"] = type;
                line["utc"] = DateTime.UtcNow.ToString("o");
                foreach (KeyValuePair<string, object> field in fields)
                {
                    if (field.Value != null)
                    {
                        line[field.Key] = field.Value;
                    }
                }
                recent.AddLast(new KeyValuePair<long, Dictionary<string, object>>(number, line));
                while (recent.Count > Kept)
                {
                    recent.RemoveFirst();
                }
            }
            pending.Enqueue(Json.Serialize(line));
            Start();
            wake.Set();
            return number;
        }

        // The lines after since, oldest first; reset when since is from another run or older than
        // the lines kept.
        public static List<Dictionary<string, object>> Since(long since, string session, int limit, out bool reset)
        {
            lock (gate)
            {
                long oldest = recent.Count == 0 ? seq + 1 : recent.First.Value.Key;
                reset = (session != null && session != Session) || since > seq || (since > 0 && since < oldest - 1);
                long from = reset ? 0 : since;
                return recent.Where(each => each.Key > from).Take(limit).Select(each => each.Value).ToList();
            }
        }

        // Overwritten, not appended, so it never wakes a tail: the last tick seen, whether paused, and when.
        public static void Status(Dictionary<string, object> fields)
        {
            fields["session"] = Session;
            fields["utc"] = DateTime.UtcNow.ToString("o");
            Interlocked.Exchange(ref status, Json.Serialize(fields));
            Start();
            wake.Set();
        }

        // On quit: write what is queued before the process ends, waiting a moment at most.
        public static void Flush(int milliseconds)
        {
            wake.Set();
            DateTime until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (!pending.IsEmpty && DateTime.UtcNow < until)
            {
                Thread.Sleep(10);
            }
        }

        private static void Start()
        {
            if (writer != null || FilePath == null)
            {
                return;
            }
            lock (gate)
            {
                if (writer != null)
                {
                    return;
                }
                writer = new Thread(Run) { IsBackground = true, Name = "RiMCP watch log" };
                writer.Start();
            }
        }

        private static void Run()
        {
            while (true)
            {
                wake.WaitOne(2000);
                string line;
                while (pending.TryDequeue(out line))
                {
                    unwritten.Add(line);
                }
                if (unwritten.Count > RetryKept)
                {
                    droppedUnwritten += unwritten.Count - RetryKept;
                    unwritten.RemoveRange(0, unwritten.Count - RetryKept);
                }
                try
                {
                    Directory.CreateDirectory(Folder);
                    if (unwritten.Count > 0)
                    {
                        Rotate();
                        using (StreamWriter file = new StreamWriter(FilePath, true))
                        {
                            if (droppedUnwritten > 0)
                            {
                                file.Write(Json.Serialize(Dto.Obj(Dto.Field("session", Session), Dto.Field("type", "linesDropped"), Dto.Field("utc", DateTime.UtcNow.ToString("o")), Dto.Field("count", droppedUnwritten), Dto.Field("why", "the file could not be written for a while"))));
                                file.Write('\n');
                            }
                            foreach (string each in unwritten)
                            {
                                file.Write(each);
                                file.Write('\n');
                            }
                        }
                        unwritten.Clear();
                        droppedUnwritten = 0;
                        failed = false;
                    }
                    string now = Interlocked.Exchange(ref status, null);
                    if (now != null)
                    {
                        // Written beside it and renamed over it, so a reader never sees half a file.
                        string temp = StatusPath + ".tmp";
                        File.WriteAllText(temp, now);
                        File.Move(temp, StatusPath, true);
                    }
                }
                catch (Exception ex)
                {
                    // A line may have reached the file before the failure; it is written again
                    // rather than lost.
                    if (!failed)
                    {
                        failed = true;
                        Log.Warning("RimMCP: could not write watch events to " + FilePath + " (kept to try again): " + ex.Message);
                    }
                }
            }
        }

        private static void Rotate()
        {
            FileInfo info = new FileInfo(FilePath);
            if (!info.Exists || info.Length < MaxBytes)
            {
                return;
            }
            File.Move(FilePath, Path.Combine(Folder, "watch-events.1.jsonl"), true);
        }
    }
}
