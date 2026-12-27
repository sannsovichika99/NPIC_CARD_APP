using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// A small list kept as a JSON array with one item per line, so the file stays readable: what students send to the
    /// Telegram bot (<see cref="StudentMessageStore"/>, <see cref="StudentPhotoStore"/>). Throws IOException /
    /// UnauthorizedAccessException when the file cannot be read or written.
    /// </summary>
    internal static class JsonListFile
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        /// <summary>
        /// The items; none when there is no file. A damaged file is never overwritten: a copy is kept beside it (or this
        /// throws), then the list starts empty.
        /// </summary>
        public static List<T> Read<T>(string path, Func<Dictionary<string, object>, T> fromDict) where T : class
        {
            if (!File.Exists(path)) return new List<T>();
            string text = File.ReadAllText(path, Utf8NoBom);
            try
            {
                var array = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text) as object[];
                if (array == null) throw new ArgumentException("Not a JSON array.");
                return array.Select(o => fromDict(o as Dictionary<string, object>)).Where(x => x != null).ToList();
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                File.Copy(path, path + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), true);
                return new List<T>();
            }
        }

        /// <summary>Writes the whole list; the old file stays as it is when that fails.</summary>
        public static void Write(string path, IEnumerable<Dictionary<string, object>> items)
        {
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            List<string> lines = items.Select(d => ser.Serialize(d)).ToList();
            string text = lines.Count == 0 ? "[]\r\n" : "[\r\n  " + string.Join(",\r\n  ", lines) + "\r\n]\r\n";

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                byte[] bytes = Utf8NoBom.GetBytes(text);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
