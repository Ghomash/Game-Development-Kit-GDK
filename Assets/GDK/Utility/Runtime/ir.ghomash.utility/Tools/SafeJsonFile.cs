using System;
using System.IO;
using UnityEngine;

namespace Ghomash.Utility
{
    public static class SafeJsonFile
    {
        public static bool Write<T>(string path, T value, bool pretty = true)
        {
            try { string dir = System.IO.Path.GetDirectoryName(path); if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir); string temp = path + ".tmp"; File.WriteAllText(temp, JsonUtility.ToJson(value, pretty)); if (File.Exists(path)) File.Delete(path); File.Move(temp, path); return true; }
            catch (Exception ex) { Debug.LogError("SafeJsonFile write failed: " + ex.Message); return false; }
        }
        public static T Read<T>(string path) where T : class
        {
            try { return !File.Exists(path) ? null : JsonUtility.FromJson<T>(File.ReadAllText(path)); }
            catch (Exception ex) { Debug.LogError("SafeJsonFile read failed: " + ex.Message); return null; }
        }
    }
}
