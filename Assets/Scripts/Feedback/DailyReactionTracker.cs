using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Breach.Feedback
{
    [DataContract]
    internal sealed class DailyReactionDocument
    {
        [DataMember(Name = "localDate", Order = 1)] public string localDate;
        [DataMember(Name = "bestReactionMs", Order = 2)] public long bestReactionMs;
    }

    public sealed class DailyReactionTracker
    {
        private readonly string _filePath;
        private readonly DataContractJsonSerializer _serializer = new DataContractJsonSerializer(typeof(DailyReactionDocument));

        public DailyReactionTracker(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("A daily reaction file path is required.", "filePath");
            }

            _filePath = filePath;
            WarmUp();
        }

        // The serializer builds itself on first use, which froze the game for up to
        // a third of a second on the first save and the first read. Going through it here puts that in loading.
        private void WarmUp()
        {
            using (MemoryStream stream = new MemoryStream())
            {
                _serializer.WriteObject(stream, new DailyReactionDocument { localDate = string.Empty });
                stream.Position = 0L;
                _serializer.ReadObject(stream);
            }
        }

        public long GetBestReactionMs(DateTime localDate)
        {
            DailyReactionDocument document = ReadDocument();
            return document != null && document.localDate == FormatDate(localDate)
                ? document.bestReactionMs
                : -1L;
        }

        public bool RecordReaction(long reactionMs, DateTime localDate)
        {
            if (reactionMs < 0L)
            {
                return false;
            }

            string date = FormatDate(localDate);
            DailyReactionDocument current = ReadDocument();
            if (current != null && current.localDate == date && reactionMs >= current.bestReactionMs)
            {
                return false;
            }

            return WriteDocument(new DailyReactionDocument
            {
                localDate = date,
                bestReactionMs = reactionMs
            });
        }

        private DailyReactionDocument ReadDocument()
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            try
            {
                using (FileStream stream = File.OpenRead(_filePath))
                {
                    DailyReactionDocument document = _serializer.ReadObject(stream) as DailyReactionDocument;
                    if (document == null || string.IsNullOrWhiteSpace(document.localDate) || document.bestReactionMs < 0L)
                    {
                        return null;
                    }

                    DateTime parsedDate;
                    return DateTime.TryParseExact(
                        document.localDate,
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out parsedDate) ? document : null;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private bool WriteDocument(DailyReactionDocument document)
        {
            string temporaryPath = _filePath + ".tmp";
            try
            {
                string directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using (MemoryStream stream = new MemoryStream())
                {
                    _serializer.WriteObject(stream, document);
                    File.WriteAllBytes(temporaryPath, stream.ToArray());
                }

                if (File.Exists(_filePath))
                {
                    try
                    {
                        File.Replace(temporaryPath, _filePath, null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(temporaryPath, _filePath, true);
                        File.Delete(temporaryPath);
                    }
                }
                else
                {
                    File.Move(temporaryPath, _filePath);
                }

                return true;
            }
            catch (Exception)
            {
                TryDelete(temporaryPath);
                return false;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }

        private static string FormatDate(DateTime localDate)
        {
            return localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}