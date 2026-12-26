// 클라우드용 규칙 테스트 받침 (Unity 없이 RulesTest 를 돌린다). 게임에는 들어가지 않는다.
// UnityEngine/UnityEditor 에서 RulesTest·Meta 가 쓰는 것만 흉내 낸다. Tutorial 은 rt.sh 가 대본 데이터 부분(static)만 잘라 넣는다.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public static class Debug
    {
        public static int Errors;
        public static void Log(object o) => Console.WriteLine(o);
        public static void LogWarning(object o) => Console.WriteLine("WARN " + o);
        public static void LogError(object o) { Errors++; Console.WriteLine(o); }
    }
    public static class Application { public static bool isBatchMode => true; public static string dataPath => System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Assets"); }
    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> d = new Dictionary<string, object>();
        public static string GetString(string k, string def = "") => d.TryGetValue(k, out var v) && v is string s ? s : def;
        public static void SetString(string k, string v) => d[k] = v;
        public static int GetInt(string k, int def = 0) => d.TryGetValue(k, out var v) && v is int i ? i : def;
        public static void SetInt(string k, int v) => d[k] = v;
        public static bool HasKey(string k) => d.ContainsKey(k);
        public static void DeleteKey(string k) => d.Remove(k);
        public static void Save() { }
    }
    public static class JsonUtility
    {
        static readonly System.Text.Json.JsonSerializerOptions O = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        public static T FromJson<T>(string s) => System.Text.Json.JsonSerializer.Deserialize<T>(s, O);
        public static string ToJson(object o) => System.Text.Json.JsonSerializer.Serialize(o, o.GetType(), O);
    }
    public static class Mathf { public static int Max(int a, int b) => Math.Max(a, b); public static int Min(int a, int b) => Math.Min(a, b); public static float Max(float a, float b) => Math.Max(a, b); public static float Min(float a, float b) => Math.Min(a, b); public static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v)); public static float Clamp(float v, float a, float b) => Math.Max(a, Math.Min(b, v)); public static float Clamp01(float v) => Clamp(v, 0, 1); public static int RoundToInt(float v) => (int)Math.Round(v); public static int FloorToInt(float v) => (int)Math.Floor(v); public static int CeilToInt(float v) => (int)Math.Ceiling(v); public static float Abs(float v) => Math.Abs(v); public static int Abs(int v) => Math.Abs(v); }
    public class MonoBehaviour { }
}
namespace UnityEditor
{
    public class MenuItem : Attribute { public MenuItem(string s) { } }
    public static class EditorApplication { public static void Exit(int code) { Console.WriteLine(code == 0 ? "RULES OK" : "RULES FAILED"); Environment.Exit(code); } }
}
namespace DiceKnight { public static class Hub { public static bool SmithOn = false; } }
static class RtMain { static int Main() { RulesTest.Run(); return UnityEngine.Debug.Errors == 0 ? 0 : 1; } }
