using System.Collections.Generic;
using UnityEngine;

namespace BrickNBreak
{
    /// <summary>
    /// A chunk of a smashed object. Lives for a while, shrinks away, then deletes itself.
    /// A global cap stops hundreds of chunks from slowing the game down.
    /// </summary>
    public class Fragment : MonoBehaviour
    {
        public static int MaxAlive = 600;
        static readonly Queue<Fragment> alive = new Queue<Fragment>();

        public float lifetime = 8f;
        const float ShrinkTime = 0.6f;

        float age;
        Vector3 startScale;
        bool shrinking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => alive.Clear();

        void Start()
        {
            startScale = transform.localScale;
            alive.Enqueue(this);
            while (alive.Count > MaxAlive)
            {
                var oldest = alive.Dequeue();
                if (oldest != null) oldest.BeginShrink();
            }
        }

        public void BeginShrink()
        {
            if (shrinking) return;
            shrinking = true;
            age = Mathf.Max(age, lifetime);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age < lifetime) return;
            float t = (age - lifetime) / ShrinkTime;
            if (t >= 1f) { Destroy(gameObject); return; }
            transform.localScale = startScale * (1f - t);
        }
    }
}
