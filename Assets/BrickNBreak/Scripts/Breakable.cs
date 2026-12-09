using System.Collections.Generic;
using UnityEngine;

namespace BrickNBreak
{
    /// <summary>
    /// Put this on any possession (sofa, TV, vase...). It takes damage from collision impulses and,
    /// when its health runs out, shatters into physics chunks and awards points.
    /// Works on objects built from several child meshes (a "compound" object).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Breakable : MonoBehaviour
    {
        [Header("Scoring")]
        public string displayName = "Thing";
        public int points = 100;

        [Header("Toughness")]
        [Tooltip("Total impulse (N·s) the object can absorb before breaking. A 3 kg brick at 20 m/s hits for roughly 50-60.")]
        public float health = 20f;
        [Tooltip("Impacts weaker than this are ignored (stops things breaking from gentle nudges).")]
        public float minImpulseToDamage = 1.5f;
        [Tooltip("Wall-mounted / hanging items start kinematic and drop when hit.")]
        public bool startsAttached = false;
        [Tooltip("Fraction of its speed the thing that smashed this keeps (it carries on through instead of bouncing back).")]
        [Range(0f, 1f)] public float hitterKeepsSpeed = 0.5f;

        [Header("Shattering")]
        [Tooltip("Optional: a pre-fractured version (e.g. made with OpenFracture). If set, it is spawned instead of auto chunks.")]
        public GameObject brokenPrefab;
        [Tooltip("Approximate size of each chunk in metres. Smaller = more pieces.")]
        public float chunkSize = 0.25f;
        [Tooltip("Upper limit on chunks for this object.")]
        public int maxChunks = 40;
        [Tooltip("How hard chunks are flung away from the hit point (m/s).")]
        public float burstSpeed = 3f;
        public float chunkLifetime = 8f;

        [Header("Audio (optional)")]
        public AudioClip breakSound;
        [Range(0f, 1f)] public float breakVolume = 0.8f;

        const float SettleTime = 0.75f;   // ignore physics settling when the scene starts

        Rigidbody rb;
        float currentHealth;
        bool broken;

        public float HealthFraction => Mathf.Clamp01(currentHealth / Mathf.Max(0.01f, health));

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            currentHealth = health;
            if (startsAttached) rb.isKinematic = true;
            ScoreManager.Instance.RegisterBreakable(this);
        }

        void OnCollisionEnter(Collision c)
        {
            if (broken || Time.timeSinceLevelLoad < SettleTime) return;

            float impulse = c.impulse.magnitude;
            if (impulse < minImpulseToDamage) return;

            if (rb.isKinematic) rb.isKinematic = false;   // knocked off the wall

            currentHealth -= impulse;
            if (currentHealth <= 0f)
            {
                Vector3 hitPoint = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
                Vector3 carry = Vector3.zero;

                if (c.rigidbody != null)
                {
                    // The physics engine has already bounced the hitter back. Since this object is
                    // now destroyed, let the hitter carry on through it instead (bricks smash
                    // through windows rather than rebounding off them).
                    float speed = c.relativeVelocity.magnitude;
                    if (speed > 0.01f)
                    {
                        Vector3 dir = c.relativeVelocity / speed;
                        // the hitter was moving towards the contact point
                        if (Vector3.Dot(dir, hitPoint - c.rigidbody.worldCenterOfMass) < 0f) dir = -dir;
                        Vector3 through = dir * speed * hitterKeepsSpeed;
                        PhysicsUtil.SetVelocity(c.rigidbody, through);
                        carry = through * 0.4f;
                    }
                }
                Break(hitPoint, carry);
            }
        }

        /// <summary>Destroy this object now (also callable from bombs, abilities, etc.).</summary>
        public void Break(Vector3 hitPoint, Vector3 extraVelocity)
        {
            if (broken) return;
            broken = true;

            ScoreManager.Instance.ItemBroken(this, transform.position);
            if (breakSound != null) AudioSource.PlayClipAtPoint(breakSound, transform.position, breakVolume);

            if (brokenPrefab != null)
                SpawnPrefabPieces(hitPoint, extraVelocity);
            else
                SpawnChunks(hitPoint, extraVelocity);

            Destroy(gameObject);
        }

        void SpawnPrefabPieces(Vector3 hitPoint, Vector3 extraVelocity)
        {
            var go = Instantiate(brokenPrefab, transform.position, transform.rotation);
            go.transform.localScale = transform.lossyScale;
            foreach (var pieceRb in go.GetComponentsInChildren<Rigidbody>())
            {
                Vector3 dir = (pieceRb.worldCenterOfMass - hitPoint).normalized;
                pieceRb.AddForce(rb.GetPointVelocity(pieceRb.worldCenterOfMass) + extraVelocity +
                                 dir * burstSpeed * Random.Range(0.5f, 1f), ForceMode.VelocityChange);
            }
            Destroy(go, chunkLifetime + 1f);
        }

        struct Part
        {
            public MeshRenderer renderer;
            public Bounds localBounds;
            public Vector3 worldSize;
        }

        void SpawnChunks(Vector3 hitPoint, Vector3 extraVelocity)
        {
            var parts = new List<Part>();
            float totalVolume = 0f;

            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Vector3 ls = r.transform.lossyScale;
                Vector3 size = Vector3.Scale(b.size, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                if (size.x < 0.001f || size.y < 0.001f || size.z < 0.001f) size = Vector3.Max(size, Vector3.one * 0.01f);
                parts.Add(new Part { renderer = r, localBounds = b, worldSize = size });
                totalVolume += size.x * size.y * size.z;
            }
            if (parts.Count == 0) return;

            // Grow the chunk size until we're inside the budget.
            float chunk = Mathf.Max(0.05f, chunkSize);
            for (int i = 0; i < 12 && CountChunks(parts, chunk) > maxChunks; i++) chunk *= 1.25f;

            float totalMass = rb.mass;
            foreach (var p in parts)
            {
                int nx = Cells(p.worldSize.x, chunk), ny = Cells(p.worldSize.y, chunk), nz = Cells(p.worldSize.z, chunk);
                Vector3 cellLocal = new Vector3(p.localBounds.size.x / nx, p.localBounds.size.y / ny, p.localBounds.size.z / nz);
                Vector3 cellWorld = new Vector3(p.worldSize.x / nx, p.worldSize.y / ny, p.worldSize.z / nz);
                float cellVolume = cellWorld.x * cellWorld.y * cellWorld.z;
                Transform t = p.renderer.transform;
                Material mat = p.renderer.sharedMaterial;

                for (int x = 0; x < nx; x++)
                for (int y = 0; y < ny; y++)
                for (int z = 0; z < nz; z++)
                {
                    Vector3 local = p.localBounds.min + Vector3.Scale(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), cellLocal);
                    Vector3 pos = t.TransformPoint(local);

                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = displayName + " chunk";
                    go.transform.SetPositionAndRotation(pos, t.rotation);
                    go.transform.localScale = cellWorld * Random.Range(0.75f, 0.95f);
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    var crb = go.AddComponent<Rigidbody>();
                    crb.mass = Mathf.Max(0.02f, totalMass * cellVolume / Mathf.Max(0.0001f, totalVolume));
                    Vector3 away = (pos - hitPoint);
                    away = away.sqrMagnitude > 0.0001f ? away.normalized : Random.onUnitSphere;
                    Vector3 v = rb.GetPointVelocity(pos) + extraVelocity +
                                (away + Random.insideUnitSphere * 0.5f) * burstSpeed * Random.Range(0.4f, 1f);
                    crb.AddForce(v, ForceMode.VelocityChange);
                    crb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.VelocityChange);

                    go.AddComponent<Fragment>().lifetime = chunkLifetime * Random.Range(0.8f, 1.2f);
                }
            }
        }

        static int Cells(float size, float chunk) => Mathf.Clamp(Mathf.CeilToInt(size / chunk - 0.01f), 1, 5);

        static int CountChunks(List<Part> parts, float chunk)
        {
            int n = 0;
            foreach (var p in parts)
                n += Cells(p.worldSize.x, chunk) * Cells(p.worldSize.y, chunk) * Cells(p.worldSize.z, chunk);
            return n;
        }
    }

    /// <summary>Small helpers that hide API renames between Unity versions.</summary>
    public static class PhysicsUtil
    {
        public static Vector3 GetVelocity(Rigidbody r)
        {
#if UNITY_6000_0_OR_NEWER
            return r.linearVelocity;
#else
            return r.velocity;
#endif
        }

        public static void SetVelocity(Rigidbody r, Vector3 v)
        {
            if (r.isKinematic) return;
#if UNITY_6000_0_OR_NEWER
            r.linearVelocity = v;
#else
            r.velocity = v;
#endif
        }
    }
}
