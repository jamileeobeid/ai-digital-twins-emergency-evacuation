using UnityEngine;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// Makes an exit clearly visible in 3D: a glowing green floor marker, a post and a floating
    /// "EXIT 01" label that always faces the camera. Turns red with "BLOCKED" when the exit is blocked.
    /// Purely cosmetic: built at runtime, nothing to set up by hand.
    /// </summary>
    [RequireComponent(typeof(ExitPoint))]
    public class ExitSign : MonoBehaviour
    {
        public float labelHeight = 3.2f;
        public float labelSize = 0.1f;   // text size in the world (bigger = larger letters)
        public Color openColor = new Color(0.1f, 0.85f, 0.35f);
        public Color blockedColor = new Color(0.9f, 0.15f, 0.15f);

        ExitPoint _exit;
        Material _mat;
        TextMesh _text;
        Transform _label;
        Camera _cam;
        bool _lastBlocked;

        void Start()
        {
            _exit = GetComponent<ExitPoint>();
            _cam = Camera.main;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _mat = new Material(shader);

            // Floor marker
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "ExitMarker";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            disc.transform.localScale = new Vector3(_exit.arrivalRadius * 2f, 0.01f, _exit.arrivalRadius * 2f);
            disc.GetComponent<Renderer>().sharedMaterial = _mat;

            // Post
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "ExitPost";
            Destroy(post.GetComponent<Collider>());
            post.transform.SetParent(transform, false);
            post.transform.localPosition = new Vector3(0f, labelHeight / 2f, 0f);
            post.transform.localScale = new Vector3(0.08f, labelHeight, 0.08f);
            post.GetComponent<Renderer>().sharedMaterial = _mat;

            // Floating label
            var labelGo = new GameObject("ExitLabel");
            _label = labelGo.transform;
            _label.SetParent(transform, false);
            _label.localPosition = new Vector3(0f, labelHeight + 0.4f, 0f);
            _text = labelGo.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _text.font = font;
            labelGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _text.fontSize = 64;
            _text.characterSize = labelSize;
            _text.anchor = TextAnchor.MiddleCenter;
            _text.alignment = TextAlignment.Center;
            _text.fontStyle = FontStyle.Bold;

            Refresh(true);
        }

        void LateUpdate()
        {
            if (_exit == null) return;
            if (_exit.isBlocked != _lastBlocked) Refresh(false);
            if (_cam == null) _cam = Camera.main;
            if (_cam != null && _label != null)
                _label.rotation = Quaternion.LookRotation(_label.position - _cam.transform.position, _cam.transform.up);
        }

        void Refresh(bool force)
        {
            _lastBlocked = _exit.isBlocked;
            var c = _lastBlocked ? blockedColor : openColor;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c); else _mat.color = c;
            string id = _exit.exitId.Replace("_", " ");
            _text.text = _lastBlocked ? id + "\nBLOCKED" : id;
            _text.color = c;
        }
    }
}
