using UnityEngine;

namespace SRCoop
{
    // Visual stand-in for a remote player: colored capsule + floating name tag.
    // No game assets are used, so this cannot break on game updates.

    public class RemoteAvatar : MonoBehaviour
    {
        Vector3 targetPos;
        float targetYaw;
        bool initialized;
        TextMesh nameTag;
        Transform tagTransform;
        Renderer bodyRenderer;

        static readonly float lerpRate = 10f;

        public static RemoteAvatar Create(int playerId, string name, Color color, Vector3 pos, float yaw)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "SRCoopPlayer" + playerId;
            // Never interfere with game physics.
            var collider = go.GetComponent<Collider>();
            if (collider != null) collider.isTrigger = true;

            Material mat = null;
            try { mat = new Material(Shader.Find("Sprites/Default")); }
            catch { }
            if (mat == null) try { mat = new Material(Shader.Find("Standard")); } catch { }
            if (mat != null) mat.color = color;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && mat != null)
            {
                renderer.material = mat;
            }

            var avatar = go.AddComponent<RemoteAvatar>();
            avatar.bodyRenderer = renderer;
            avatar.targetPos = pos;
            avatar.targetYaw = yaw;
            avatar.CreateNameTag(name, color);
            go.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            go.transform.position = pos;
            return avatar;
        }

        void CreateNameTag(string name, Color color)
        {
            try
            {
                var tagGo = new GameObject("SRCoopName" + name);
                tagGo.transform.parent = transform;
                tagGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                var tm = tagGo.AddComponent<TextMesh>();
                tm.text = name;
                tm.fontSize = 24;
                tm.characterSize = 0.28f;
                tm.color = color;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                try { tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch { }
                nameTag = tm;
                tagTransform = tagGo.transform;
            }
            catch { }
        }

        public void SetTarget(Vector3 pos, float yaw)
        {
            targetPos = pos;
            targetYaw = yaw;
            if (!initialized)
            {
                transform.position = AdjustPos(pos);
                initialized = true;
            }
        }

        public void SetName(string name)
        {
            if (nameTag != null) nameTag.text = name;
        }

        static Vector3 AdjustPos(Vector3 headPos)
        {
            // Camera position is roughly at head height; put the capsule torso below it.
            return headPos - new Vector3(0f, 0.45f, 0f);
        }

        void Update()
        {
            float t = Mathf.Clamp(Time.deltaTime * lerpRate, 0f, 1f);
            Vector3 p = AdjustPos(targetPos);
            transform.position = Vector3.Lerp(transform.position, p, t);

            float yaw = transform.rotation.eulerAngles.y;
            float d = Mathf.Repeat(targetYaw - yaw, 360f);
            if (d > 180f) d -= 360f;
            yaw += d * t;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        void OnDestroy()
        {
            if (bodyRenderer != null && bodyRenderer.material != null)
            {
                try { Object.Destroy(bodyRenderer.material); } catch { }
            }
        }
    }
}
