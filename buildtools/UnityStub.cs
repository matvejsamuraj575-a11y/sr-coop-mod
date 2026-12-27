// Minimal compile-time stub of UnityEngine for Unity 5.6 (single UnityEngine.dll era).
// Compile-time only: never shipped to the game. At runtime the plugin binds to the
// game's own UnityEngine assembly (same simple name, AssemblyVersion 0.0.0.0).
// Keep this list small: only members actually used by the mod.

using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0f, 0f); } }
        public static Vector2 one { get { return new Vector2(1f, 1f); } }
        public float magnitude { get { return Mathf.Sqrt(x * x + y * y); } }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t)
        {
            return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 forward { get { return new Vector3(0f, 0f, 1f); } }
        public static Vector3 down { get { return new Vector3(0f, -1f, 0f); } }
        public static Vector3 back { get { return new Vector3(0f, 0f, -1f); } }
        public static Vector3 right { get { return new Vector3(1f, 0f, 0f); } }
        public static Vector3 left { get { return new Vector3(-1f, 0f, 0f); } }
        public float magnitude { get { return Mathf.Sqrt(x * x + y * y + z * z); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public Vector3 normalized
        {
            get
            {
                float m = magnitude;
                if (m > 1e-6f) return new Vector3(x / m, y / m, z / m);
                return zero;
            }
        }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator *(Vector3 a, float d) { return new Vector3(a.x * d, a.y * d, a.z * d); }
        public static Vector3 operator *(float d, Vector3 a) { return a * d; }
        public static bool operator ==(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude < 1e-8f; }
        public static bool operator !=(Vector3 a, Vector3 b) { return !(a == b); }
        public override bool Equals(object o) { return o is Vector3 && this == (Vector3)o; }
        public override int GetHashCode() { return x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2); }
        public override string ToString() { return "(" + x + ", " + y + ", " + z + ")"; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Vector3 eulerAngles { get { return new Vector3(0f, 0f, 0f); } }
        public static Quaternion identity { get { Quaternion q; q.x = 0f; q.y = 0f; q.z = 0f; q.w = 1f; return q; } }
        public static Quaternion Euler(float x, float y, float z)
        {
            x = x * 0.5f * Mathf.Deg2Rad; y = y * 0.5f * Mathf.Deg2Rad; z = z * 0.5f * Mathf.Deg2Rad;
            float sx = Mathf.Sin(x), cx = Mathf.Cos(x), sy = Mathf.Sin(y), cy = Mathf.Cos(y), sz = Mathf.Sin(z), cz = Mathf.Cos(z);
            Quaternion q;
            q.x = sx * cy * cz - cx * sy * sz;
            q.y = cx * sy * cz + sx * cy * sz;
            q.z = cx * cy * sz - sx * sy * cz;
            q.w = cx * cy * cz + sx * sy * sz;
            return q;
        }
        public Quaternion Inverse()
        {
            Quaternion q;
            float n = x * x + y * y + z * z + w * w;
            if (n < 1e-8f) { q = identity; return q; }
            q.x = -x / n; q.y = -y / n; q.z = -z / n; q.w = w / n;
            return q;
        }
        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            Quaternion r;
            r.w = a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z;
            r.x = a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y;
            r.y = a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x;
            r.z = a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w;
            return r;
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1f; }
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color red { get { return new Color(1f, 0f, 0f); } }
        public static Color green { get { return new Color(0f, 1f, 0f); } }
                ic static Color blue { get { return new Color(0f, 0f, 1f); } }
        public static Color white { get { return new Color(1f, 1f, 1f); } }
        public static Color black { get { return new Color(0f, 0f, 0f); } }
        public static Color yellow { get { return new Color(1f, 0.92f, 0.016f); } }
        public static Color cyan { get { return new Color(0f, 1f, 1f); } }
        public static Color gray { get { return new Color(0.5f, 0.5f, 0.5f); } }
        public static Color magenta { get { return new Color(1f, 0f, 1f); } }
        public static Color operator *(Color c, float s) { return new Color(c.r * s, c.g * s, c.b * s, c.a); }
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height)
        {
            this.x = x; this.y = y; this.width = width; this.height = height;
        }
    }

    public enum PrimitiveType
    {
        Sphere = 0,
        Capsule = 1,
        Cylinder = 2,
        Cube = 3,
        Plane = 4
    }
    public enum TextAnchor
    {
        UpperLeft = 0, UpperCenter = 1, UpperRight = 2,
        MiddleLeft = 3, MiddleCenter = 4, MiddleRight = 5,
        LowerLeft = 6, LowerCenter = 7, LowerRight = 8
    }

    public enum TextAlignment
    {
        Left = 0, Center = 1, Right = 2
    }

    public enum FontStyle
    {
        Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3
    }

    public enum EventType
    {
        MouseDown = 0, MouseUp = 1, MouseMove = 2, MouseDrag = 3,
        KeyDown = 4, KeyUp = 5, ScrollWheel = 6,
        Repaint = 7, Layout = 8,
        DragUpdated = 9, DragPerform = 10, DragExited = 11,
        IgnoreDrag = 12, Used = 13, Command = 14
    }

    // Only the key codes used by the mod (values must match the real enum).
    public enum KeyCode
    {
        None = -1,
        Backspace = 8,
        Tab = 9,
        Return = 13,
        Escape = 27,
        Space = 32,
        Minus = 45,
        Alpha0 = 48, Alpha1 = 49, Alpha2 = 50, Alpha3 = 51, Alpha4 = 52,
        Alpha5 = 53, Alpha6 = 54, Alpha7 = 55, Alpha8 = 56, Alpha9 = 57,
        A = 97, B = 98, C = 99, D = 100, E = 101, F = 102, G = 103, H = 104,
        I = 105, J = 106, K = 107, L = 108, M = 109, N = 110, O = 111,
        P = 112, Q = 113, R = 114, S = 115, T = 116, U = 117, V = 118,
        W = 119, X = 120, Y = 121, Z = 122,
        BackQuote = 96,
        KeypadEnter = 271,
        F1 = 282, F2 = 283, F3 = 284, F4 = 285, F5 = 286, F6 = 287,
        F7 = 288, F8 = 289, F9 = 290, F10 = 291, F11 = 292, F12 = 293,
        RightShift = 303, LeftShift = 304,
        RightControl = 305, LeftControl = 306,
        RightAlt = 307, LeftAlt = 308,
        Delete = 127
    }
    public class Object
    {
        public string name { get; set; }
        public static void DontDestroyOnLoad(Object target) { }
        public static void Destroy(Object target) { }
        public static void Destroy(Object target, float t) { }
        public static T FindObjectOfType<T>() where T : Object { return null; }
    }

    public class Component : Object
    {
        public Transform transform { get; private set; }
        public GameObject gameObject { get; private set; }
        public T GetComponent<T>() where T : Component { return null; }
        public T GetComponentInParent<T>() where T : Component { return null; }
        public T GetComponentInChildren<T>() where T : Component { return null; }
        public bool CompareTag(string tag) { return false; }
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; }
    }

    public class MonoBehaviour : Behaviour
    {
    }

    public class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string name) { }
        public GameObject(string name, params Type[] components) { }
        public Transform transform { get; private set; }
        public bool activeSelf { get; private set; }
        public bool activeInHierarchy { get; private set; }
        public int layer { get; set; }
        public T AddComponent<T>() where T : Component { return null; }
        public T GetComponent<T>() where T : Component { return null; }
        public void SetActive(bool value) { }
        public static GameObject CreatePrimitive(PrimitiveType type) { return null; }
        public static GameObject Find(string name) { return null; }
    }

    public class Transform : Component
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 localScale { get; set; }
        public Transform parent { get; set; }
        public Transform root { get; private set; }
        public int childCount { get; private set; }
        public void SetParent(Transform parent) { }
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public Transform GetChild(int index) { return null; }
    }
    public class Collider : Component
    {
        public bool isTrigger { get; set; }
    }

    public class Renderer : Component
    {
        public Material material { get; set; }
    }

    public class MeshRenderer : Renderer
    {
    }

    public class Camera : Behaviour
    {
        public static Camera main { get; private set; }
        public static Camera current { get; private set; }
        public float fieldOfView { get; set; }
        public bool orthographic { get; set; }
    }

    public class Shader : Object
    {
        public static Shader Find(string name) { return null; }
    }

    public class Material : Object
    {
        public Material(Shader shader) { }
        public Color color { get; set; }
        public Color mainColor { get; set; }
    }

    public class Font : Object
    {
    }

    public class TextMesh : Component
    {
        public string text { get; set; }
        public Font font { get; set; }
        public float characterSize { get; set; }
        public int fontSize { get; set; }
        public FontStyle fontStyle { get; set; }
        public Color color { get; set; }
        public TextAnchor anchor { get; set; }
        public TextAlignment alignment { get; set; }
    }

    public static class Resources
    {
        public static T GetBuiltinResource<T>(string path) where T : Object { return null; }
    }

    public static class Time
    {
        public static float time { get; private set; }
        public static float deltaTime { get; private set; }
        public static float realtimeSinceStartup { get; private set; }
        public static float timeScale { get; set; }
        public static float fixedDeltaTime { get; set; }
    }
    public static class Mathf
    {
        public static float Deg2Rad { get { return 0.0174532925f; } }
        public static float Rad2Deg { get { return 57.2957795f; } }
        public static float Abs(float v) { return v < 0f ? -v : v; }
        public static float Sin(float v) { return 0f; }
        public static float Cos(float v) { return 1f; }
        public static float Sqrt(float v) { return 0f; }
        public static int Abs(int v) { return v < 0 ? -v : v; }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static int Min(int a, int b) { return a < b ? a : b; }
        public static int Max(int a, int b) { return a > b ? a : b; }
        public static float Clamp(float v, float min, float max) { return v < min ? min : (v > max ? max : v); }
        public static int Clamp(int v, int min, int max) { return v < min ? min : (v > max ? max : v); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp(t, 0f, 1f); }
        public static float Repeat(float t, float length) { return 0f; }
        public static bool Approximately(float a, float b) { return true; }
    }

    public static class Application
    {
        public static bool runInBackground { get; set; }
        public static bool isPlaying { get; private set; }
    }

    public static class Input
    {
        public static bool GetKey(KeyCode key) { return false; }
        public static bool GetKeyDown(KeyCode key) { return false; }
        public static bool GetKeyUp(KeyCode key) { return false; }
        public static bool anyKey { get; private set; }
    }

    public static class Screen
    {
        public static int width { get; private set; }
        public static int height { get; private set; }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }

    public static class GUIUtility
    {
        public static string systemCopyBuffer { get; set; }
        public static void FocusControl(string controlName) { }
        public static string GetNameOfFocusedControl() { return ""; }
    }

    // ---------------- IMGUI ----------------

    public delegate void WindowFunction(int windowId);

    public class GUILayoutOption
    {
        internal GUILayoutOption() { }
    }
    public class GUIStyleState
    {
        public Color textColor { get; set; }
        public Texture2D background { get; set; }
    }

    public class Texture2D : Object
    {
    }

    public class RectOffset
    {
        public RectOffset() { }
        public RectOffset(int left, int right, int top, int bottom) { }
        public int left { get; set; }
        public int right { get; set; }
        public int top { get; set; }
        public int bottom { get; set; }
    }

    public class GUIStyle
    {
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
        public GUIStyleState normal { get; set; }
        public GUIStyleState hover { get; set; }
        public GUIStyleState active { get; set; }
        public FontStyle fontStyle { get; set; }
        public int fontSize { get; set; }
        public TextAnchor alignment { get; set; }
        public RectOffset padding { get; set; }
        public RectOffset margin { get; set; }
        public bool wordWrap { get; set; }
        public bool richText { get; set; }
        public float fixedHeight { get; set; }
        public bool stretchHeight { get; set; }
    }

    public class GUIContent
    {
        public GUIContent() { }
        public GUIContent(string text) { }
        public GUIContent(string text, string tooltip) { }
        public string text { get; set; }
    }

    public class GUISkin
    {
        public GUIStyle label { get; set; }
        public GUIStyle box { get; set; }
        public GUIStyle button { get; set; }
        public GUIStyle textField { get; set; }
        public GUIStyle textArea { get; set; }
        public GUIStyle window { get; set; }
        public GUIStyle toggle { get; set; }
        public GUIStyle horizontalSlider { get; set; }
        public GUIStyle horizontalSliderThumb { get; set; }
    }
    public class GUI
    {
        public static GUISkin skin { get; private set; }
        public static Color backgroundColor { get; set; }
        public static Color contentColor { get; set; }
        public static Color color { get; set; }

        public static void Box(Rect position, string text) { }
        public static void Label(Rect position, string text) { }
        public static void Label(Rect position, string text, GUIStyle style) { }
        public static bool Button(Rect position, string text) { return false; }
        public static string TextField(Rect position, string text) { return text; }
        public static string TextField(Rect position, string text, int maxLength) { return text; }
        public static string TextArea(Rect position, string text) { return text; }
        public static bool Toggle(Rect position, bool value, string text) { return value; }
        public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition) { return scrollPosition; }
        public static Vector2 BeginScrollView(Rect position, Vector2 scrollPosition, params GUILayoutOption[] layoutOptions) { return scrollPosition; }
        public static void EndScrollView() { }
        public static Rect Window(int id, Rect clientRect, WindowFunction func, string title) { return clientRect; }
        public static Rect Window(int id, Rect clientRect, WindowFunction func, string title, GUIStyle style) { return clientRect; }
        public static void DragWindow(Rect position) { }
        public static void SetNextControlName(string name) { }
    }

    public static class GUILayout
    {
        public static void BeginArea(Rect area) { }
        public static void BeginArea(Rect area, string text) { }
        public static void BeginArea(Rect area, string text, GUIStyle style) { }
        public static void EndArea() { }
        public static void BeginHorizontal() { }
        public static void BeginHorizontal(params GUILayoutOption[] options) { }
        public static void BeginHorizontal(GUIStyle style, params GUILayoutOption[] options) { }
        public static void EndHorizontal() { }
        public static void BeginVertical() { }
        public static void BeginVertical(params GUILayoutOption[] options) { }
        public static void BeginVertical(GUIStyle style, params GUILayoutOption[] options) { }
        public static void EndVertical() { }
        public static void Space(float pixels) { }
        public static void FlexibleSpace() { }
        public static GUILayoutOption Width(float width) { return null; }
        public static GUILayoutOption Height(float height) { return null; }
        public static GUILayoutOption ExpandWidth(bool expand) { return null; }
        public static GUILayoutOption ExpandHeight(bool expand) { return null; }
        public static GUILayoutOption MinWidth(float minWidth) { return null; }
        public static GUILayoutOption MaxWidth(float maxWidth) { return null; }
        public static GUILayoutOption MinHeight(float minHeight) { return null; }
        public static void Label(string text) { }
        public static void Label(string text, params GUILayoutOption[] options) { }
        public static void Label(string text, GUIStyle style, params GUILayoutOption[] options) { }
        public static void Label(GUIContent content) { }
        public static void Box(string text) { }
        public static void Box(string text, params GUILayoutOption[] options) { }
        public static bool Button(string text) { return false; }
        public static bool Button(string text, params GUILayoutOption[] options) { return false; }
        public static bool Button(string text, GUIStyle style, params GUILayoutOption[] options) { return false; }
        public static bool Toggle(bool value, string text) { return value; }
        public static bool Toggle(bool value, string text, params GUILayoutOption[] options) { return value; }
        public static string TextField(string text) { return text; }
        public static string TextField(string text, params GUILayoutOption[] options) { return text; }
        public static string TextField(string text, int maxLength) { return text; }
        public static string TextField(string text, int maxLength, params GUILayoutOption[] options) { return text; }
        public static string TextArea(string text, params GUILayoutOption[] options) { return text; }
        public static string TextArea(string text, GUIStyle style, params GUILayoutOption[] options) { return text; }
        public static string PasswordField(string password, char maskChar, params GUILayoutOption[] options) { return password; }
        public static Rect Window(int id, Rect clientRect, WindowFunction func, string title) { return clientRect; }
        public static Rect Window(int id, Rect clientRect, WindowFunction func, string title, params GUILayoutOption[] options) { return clientRect; }
        public static Rect Window(int id, Rect clientRect, WindowFunction func, string title, GUIStyle style, params GUILayoutOption[] options) { return clientRect; }
        public static Vector2 BeginScrollView(Vector2 scrollPosition) { return scrollPosition; }
        public static Vector2 BeginScrollView(Vector2 scrollPosition, params GUILayoutOption[] options) { return scrollPosition; }
        public static Vector2 BeginScrollView(Vector2 scrollPosition, GUIStyle style, params GUILayoutOption[] options) { return scrollPosition; }
        public static void EndScrollView() { }
    }
}
