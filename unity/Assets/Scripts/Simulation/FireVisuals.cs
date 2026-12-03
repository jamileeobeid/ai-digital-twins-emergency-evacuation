using System.Collections.Generic;
using UnityEngine;

namespace EvacTwin.Simulation
{
    /// <summary>
    /// Visual layer for a FireHazard: flames that spread with the fire's radius, a smoke column,
    /// and a crackling sound. Purely cosmetic: the simulation logic stays in FireHazard.
    /// Flame/smoke prefabs come from the Unity Particle Pack (EffectExamples/FireExplosionEffects),
    /// e.g. FlamesParticleEffect and SmokeEffect.
    /// </summary>
    [RequireComponent(typeof(FireHazard))]
    public class FireVisuals : MonoBehaviour
    {
        public GameObject flamePrefab;
        public GameObject smokePrefab;
        public AudioClip crackleSound;

        [Tooltip("One extra flame per this many square metres of burning area.")]
        public float areaPerFlame = 2f;
        public int maxFlames = 30;
        [Tooltip("Scale of each flame effect.")]
        public float flameScale = 1f;

        FireHazard _fire;
        readonly List<GameObject> _flames = new List<GameObject>();
        GameObject _smoke;
        AudioSource _audio;
        System.Random _rng;
        float _shownRadius = -1f;

        void Awake()
        {
            _fire = GetComponent<FireHazard>();
            _rng = new System.Random(_fire.fireId.GetHashCode());
        }

        void Update()
        {
            if (!_fire.IsBurning) { if (_shownRadius >= 0f) ClearAll(); return; }

            float r = _fire.CurrentRadius;
            if (Mathf.Abs(r - _shownRadius) < 0.01f) return;
            _shownRadius = r;

            // Flames: more of them as the burning area grows, spread inside the circle
            int target = Mathf.Clamp(1 + Mathf.FloorToInt(Mathf.PI * r * r / Mathf.Max(0.1f, areaPerFlame)), 1, maxFlames);
            while (flamePrefab != null && _flames.Count < target)
            {
                Vector3 local = Vector3.zero;
                if (_flames.Count > 0)
                {
                    float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                    float d = Mathf.Sqrt((float)_rng.NextDouble()) * r * 0.9f;
                    local = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                }
                var f = Instantiate(flamePrefab, transform);
                f.transform.localPosition = local;
                f.transform.localRotation = Quaternion.identity;
                f.transform.localScale = Vector3.one * flameScale;
                _flames.Add(f);
            }

            // Smoke: one column in the middle that grows with the fire
            if (smokePrefab != null)
            {
                if (_smoke == null)
                {
                    _smoke = Instantiate(smokePrefab, transform);
                    _smoke.transform.localPosition = new Vector3(0f, 1f, 0f);
                }
                _smoke.transform.localScale = Vector3.one * Mathf.Clamp(r / 2f, 0.5f, 3f);
            }

            // Sound
            if (crackleSound != null)
            {
                if (_audio == null)
                {
                    _audio = gameObject.AddComponent<AudioSource>();
                    _audio.clip = crackleSound;
                    _audio.loop = true;
                    _audio.spatialBlend = 0.6f;
                }
                if (!_audio.isPlaying) _audio.Play();
            }
        }

        void ClearAll()
        {
            foreach (var f in _flames) if (f != null) Destroy(f);
            _flames.Clear();
            if (_smoke != null) Destroy(_smoke);
            _smoke = null;
            if (_audio != null) _audio.Stop();
            _shownRadius = -1f;
            _rng = new System.Random(_fire.fireId.GetHashCode());   // same flame layout every run
        }
    }
}
