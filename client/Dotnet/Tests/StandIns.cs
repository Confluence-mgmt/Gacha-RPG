using System;
using System.Collections.Generic;
using System.Linq;

// The few things of Unity that Game/FramePlayer/*.cs uses, so that its order of freeing can be seen without Unity. They only take
// notes. They show what our code asks for, never how the real Unity takes it.
namespace UnityEngine
{
    public class Object
    {
        public static readonly List<string> Notes = new();
        private static readonly List<Object> Later = new();
        private bool _gone;

        public string name { get; set; } = "";

        public static void Destroy(Object made) => Later.Add(made);

        public static void DestroyImmediate(Object made) => made.Go("destroyed");

        /// <summary>What Unity does at the end of a frame.</summary>
        public static void EndFrame()
        {
            foreach (var made in Later.ToArray()) made.Go("destroyed");
            Later.Clear();
        }

        public static bool operator ==(Object? a, Object? b) => ReferenceEquals(a is { _gone: true } ? null : a, b is { _gone: true } ? null : b);
        public static bool operator !=(Object? a, Object? b) => !(a == b);
        public override bool Equals(object? other) => ReferenceEquals(this, other);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        internal virtual void Go(string how)
        {
            if (_gone) Notes.Add($"{GetType().Name} {how} twice");
            _gone = true;
            var held = this is Sprite sprite && SpriteRenderer.All.Any(r => ReferenceEquals(r.Held, sprite));
            Notes.Add($"{GetType().Name} {how}{(held ? " while a renderer holds it" : "")}");
        }
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new();
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; } = null!;
        public Transform transform => gameObject.transform;
    }

    public class MonoBehaviour : Component { }

    public sealed class Transform : Component
    {
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; } = new(1, 1, 1);
        public void SetParent(Transform? parent, bool stays) { }
        public Vector3 TransformPoint(Vector3 point) => point;
    }

    public sealed class GameObject : Object
    {
        private readonly List<Component> _parts = new();

        public GameObject(string name)
        {
            this.name = name;
            transform = AddComponent<Transform>();
        }

        public Transform transform { get; }

        public T AddComponent<T>() where T : Component, new()
        {
            var part = new T { gameObject = this };
            _parts.Add(part);
            return part;
        }

        internal override void Go(string how)
        {
            base.Go(how);
            foreach (var part in _parts) part.GetType().GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(part, null);
        }
    }

    public sealed class SpriteRenderer : Component
    {
        internal static readonly List<SpriteRenderer> All = new();
        public SpriteRenderer() => All.Add(this);
        internal Sprite? Held { get; private set; }
        public Sprite? sprite { get => Held == null ? null : Held; set => Held = value; }
        public Color color { get; set; }
        public int sortingOrder { get; set; }
    }

    public sealed class Sprite : Object
    {
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit, uint extrude, SpriteMeshType mesh, Vector4 border, bool physics) => new();
    }

    public sealed class Texture2D : Object
    {
        public Texture2D(int width, int height) => (this.width, this.height) = (width, height);
        public int width { get; }
        public int height { get; }
    }

    public sealed class TextAsset : Object { public string text => ""; }

    public static class Resources
    {
        public static Func<string, Object?> From { get; set; } = _ => null;
        public static T? Load<T>(string path) where T : Object => From(path) as T;
        public static void UnloadAsset(Object asset) => asset.Go("unloaded");
    }

    public enum SpriteMeshType { FullRect }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }

    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType when) { } }
    public sealed class DisallowMultipleComponentAttribute : Attribute { }

    public struct Vector2 { public Vector2(float x, float y) { } }
    public struct Rect { public Rect(float x, float y, float width, float height) { } }
    public struct Color { }
    public struct Vector4 { public static Vector4 zero => default; }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) => (this.x, this.y, this.z) = (x, y, z);
        public static Vector3 operator /(Vector3 a, float b) => new(a.x / b, a.y / b, a.z / b);
    }
}

namespace UnityEngine.Rendering
{
    public sealed class SortingGroup : Component { public int sortingOrder { get; set; } }
}
