using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace Breach.Core
{
    [DataContract]
    public sealed class LeaderboardEntry
    {
        [DataMember(Name = "playerTag", Order = 1)] public string playerTag;
        [DataMember(Name = "score", Order = 2)] public long score;
        [DataMember(Name = "avgReactionMs", Order = 3)] public double avgReactionMs;
        [DataMember(Name = "roomsCleared", Order = 4)] public int roomsCleared;
        [DataMember(Name = "timestamp", Order = 5)] public string timestamp;
    }

    [DataContract]
    public sealed class LeaderboardDocument
    {
        [DataMember(Name = "entries", Order = 1)] public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
    }

    public sealed class LeaderboardManager
    {
        public const int MaximumEntries = 10;
        private const string DefaultPlayerTag = "C9F";

        private readonly string _filePath;
        private readonly DataContractJsonSerializer _serializer = new DataContractJsonSerializer(typeof(LeaderboardDocument));

        public LeaderboardManager(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("A leaderboard file path is required.", "filePath");
            }

            _filePath = filePath;
            WarmUp();
        }

        // The serializer builds itself on first use, which froze the game for a third of a second
        // each on the first save and the first read. Going through it here puts that in loading.
        private void WarmUp()
        {
            LeaderboardDocument sample = new LeaderboardDocument();
            sample.entries.Add(new LeaderboardEntry { playerTag = DefaultPlayerTag, avgReactionMs = 0.5d, timestamp = string.Empty });
            using (MemoryStream stream = new MemoryStream())
            {
                _serializer.WriteObject(stream, sample);
                stream.Position = 0L;
                _serializer.ReadObject(stream);
            }
        }

        public List<LeaderboardEntry> GetTopEntries()
        {
            List<LeaderboardEntry> entries = ReadEntries();
            SortAndTrim(entries);

            List<LeaderboardEntry> snapshot = new List<LeaderboardEntry>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                snapshot.Add(Clone(entries[i]));
            }

            return snapshot;
        }

        public bool SaveRun(string playerTag, long score, double avgReactionMs, int roomsCleared)
        {
            if (score < 0L || roomsCleared < 0 || double.IsNaN(avgReactionMs) ||
                double.IsInfinity(avgReactionMs) || avgReactionMs < 0d)
            {
                return false;
            }

            List<LeaderboardEntry> entries = ReadEntries();
            entries.Add(new LeaderboardEntry
            {
                playerTag = NormalizePlayerTag(playerTag),
                score = score,
                avgReactionMs = avgReactionMs,
                roomsCleared = roomsCleared,
                timestamp = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            });
            SortAndTrim(entries);
            return WriteEntries(entries);
        }

        private List<LeaderboardEntry> ReadEntries()
        {
            if (!File.Exists(_filePath))
            {
                return new List<LeaderboardEntry>();
            }

            try
            {
                byte[] json = File.ReadAllBytes(_filePath);
                using (MemoryStream stream = new MemoryStream(json))
                {
                    LeaderboardDocument document = _serializer.ReadObject(stream) as LeaderboardDocument;
                    if (document == null || document.entries == null)
                    {
                        return new List<LeaderboardEntry>();
                    }

                    List<LeaderboardEntry> entries = new List<LeaderboardEntry>(document.entries.Count);
                    for (int i = 0; i < document.entries.Count; i++)
                    {
                        LeaderboardEntry entry = document.entries[i];
                        if (IsValidEntry(entry))
                        {
                            entry.playerTag = NormalizePlayerTag(entry.playerTag);
                            entries.Add(entry);
                        }
                    }

                    return entries;
                }
            }
            catch (SerializationException)
            {
                return new List<LeaderboardEntry>();
            }
            catch (XmlException)
            {
                return new List<LeaderboardEntry>();
            }
            catch (FormatException)
            {
                return new List<LeaderboardEntry>();
            }
            catch (IOException)
            {
                return new List<LeaderboardEntry>();
            }
            catch (UnauthorizedAccessException)
            {
                return new List<LeaderboardEntry>();
            }
        }

        private bool WriteEntries(List<LeaderboardEntry> entries)
        {
            string directory = Path.GetDirectoryName(_filePath);
            string temporaryPath = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using (MemoryStream stream = new MemoryStream())
                {
                    _serializer.WriteObject(stream, new LeaderboardDocument { entries = entries });
                    File.WriteAllBytes(temporaryPath, stream.ToArray());
                }

                if (File.Exists(_filePath))
                {
                    File.Replace(temporaryPath, _filePath, null);
                }
                else
                {
                    File.Move(temporaryPath, _filePath);
                }

                return true;
            }
            catch (SerializationException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    try
                    {
                        File.Delete(temporaryPath);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
            }
        }

        private static bool IsValidEntry(LeaderboardEntry entry)
        {
            return entry != null && entry.score >= 0L && entry.roomsCleared >= 0 &&
                   !double.IsNaN(entry.avgReactionMs) && !double.IsInfinity(entry.avgReactionMs) &&
                   entry.avgReactionMs >= 0d;
        }

        private static string NormalizePlayerTag(string playerTag)
        {
            if (string.IsNullOrWhiteSpace(playerTag))
            {
                return DefaultPlayerTag;
            }

            string normalized = playerTag.Trim().ToUpperInvariant();
            if (normalized.Length != 3)
            {
                return DefaultPlayerTag;
            }

            for (int i = 0; i < normalized.Length; i++)
            {
                char character = normalized[i];
                if (!((character >= 'A' && character <= 'Z') || (character >= '0' && character <= '9')))
                {
                    return DefaultPlayerTag;
                }
            }

            return normalized;
        }

        private static void SortAndTrim(List<LeaderboardEntry> entries)
        {
            entries.Sort(delegate(LeaderboardEntry left, LeaderboardEntry right)
            {
                int scoreOrder = right.score.CompareTo(left.score);
                if (scoreOrder != 0)
                {
                    return scoreOrder;
                }

                int reactionOrder = TieReaction(left).CompareTo(TieReaction(right));
                if (reactionOrder != 0)
                {
                    return reactionOrder;
                }

                int roomsOrder = right.roomsCleared.CompareTo(left.roomsCleared);
                return roomsOrder != 0 ? roomsOrder : string.CompareOrdinal(left.timestamp, right.timestamp);
            });

            if (entries.Count > MaximumEntries)
            {
                entries.RemoveRange(MaximumEntries, entries.Count - MaximumEntries);
            }
        }

        // 0 is saved when a run had too few responses to average, so it ranks behind any real time.
        private static double TieReaction(LeaderboardEntry entry)
        {
            return entry.avgReactionMs > 0d ? entry.avgReactionMs : double.MaxValue;
        }

        private static LeaderboardEntry Clone(LeaderboardEntry entry)
        {
            return new LeaderboardEntry
            {
                playerTag = entry.playerTag,
                score = entry.score,
                avgReactionMs = entry.avgReactionMs,
                roomsCleared = entry.roomsCleared,
                timestamp = entry.timestamp
            };
        }
    }
}