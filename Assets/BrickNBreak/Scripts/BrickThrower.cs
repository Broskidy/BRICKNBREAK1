using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace BrickNBreak
{
    /// <summary>
    /// Simple test launcher. Put it on the camera.
    ///  - Aim with the mouse.
    ///  - Hold left mouse to charge power (it swings up and down), release to throw.
    ///  - Mouse wheel changes the lob angle.
    ///  - R restarts the scene (save the scene first).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BrickThrower : MonoBehaviour
    {
        [Header("Brick")]
        public GameObject brickPrefab;                 // optional: your own brick model (needs a Rigidbody)
        public Material brickMaterial;                 // used when no prefab is set
        public Vector3 brickSize = new Vector3(0.43f, 0.13f, 0.2f); // a comically large brick
        public float brickMass = 3f;
        public int maxBricks = 20;
        public float brickLifetime = 20f;

        [Header("Launch")]
        public float minSpeed = 10f;
        public float maxSpeed = 35f;
        public float chargeTime = 1.2f;                // seconds for the meter to go empty -> full
        [Range(0f, 45f)] public float lobAngle = 8f;
        public Vector3 spawnOffset = new Vector3(0.4f, -0.3f, 0.8f);

        [Header("Aim line")]
        public bool showTrajectory = true;
        public int trajectoryPoints = 40;

        Camera cam;
        LineRenderer line;
        float charge;
        bool charging;
        readonly System.Collections.Generic.Queue<GameObject> bricks = new System.Collections.Generic.Queue<GameObject>();

        void Awake()
        {
            cam = GetComponent<Camera>();
            line = gameObject.AddComponent<LineRenderer>();
            line.widthMultiplier = 0.05f;
            line.positionCount = 0;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null) line.sharedMaterial = new Material(shader);
            line.startColor = new Color(1f, 0.9f, 0.2f, 0.9f);
            line.endColor = new Color(1f, 0.3f, 0.1f, 0.1f);
        }

        void Update()
        {
            lobAngle = Mathf.Clamp(lobAngle + ScrollDelta() * 2f, 0f, 45f);

            if (FirePressed()) { charging = true; charge = 0f; }
            if (charging && FireHeld()) charge += Time.deltaTime / chargeTime;
            float power = Mathf.PingPong(charge, 1f);

            Vector3 origin = transform.TransformPoint(spawnOffset);
            Vector3 velocity = LaunchDirection() * Mathf.Lerp(minSpeed, maxSpeed, charging ? power : 0.5f);

            if (showTrajectory) DrawTrajectory(origin, velocity);

            if (charging && FireReleased())
            {
                charging = false;
                Throw(origin, velocity);
            }

            if (ResetPressed()) RestartScene();
        }

        Vector3 LaunchDirection()
        {
            Ray ray = cam.ScreenPointToRay(MousePosition());
            return Quaternion.AngleAxis(-lobAngle, transform.right) * ray.direction;
        }

        void Throw(Vector3 origin, Vector3 velocity)
        {
            GameObject brick;
            if (brickPrefab != null)
            {
                brick = Instantiate(brickPrefab, origin, Quaternion.LookRotation(velocity));
            }
            else
            {
                brick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                brick.name = "Brick";
                brick.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(velocity));
                brick.transform.localScale = brickSize;
                if (brickMaterial != null) brick.GetComponent<MeshRenderer>().sharedMaterial = brickMaterial;
            }

            var rb = brick.GetComponent<Rigidbody>();
            if (rb == null) rb = brick.AddComponent<Rigidbody>();
            rb.mass = brickMass;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // stops it tunnelling through glass
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.AddForce(velocity, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange); // comedic tumble

            bricks.Enqueue(brick);
            while (bricks.Count > maxBricks)
            {
                var old = bricks.Dequeue();
                if (old != null) Destroy(old);
            }
            Destroy(brick, brickLifetime);
        }

        void DrawTrajectory(Vector3 origin, Vector3 velocity)
        {
            line.positionCount = trajectoryPoints;
            float step = 0.05f;
            Vector3 g = Physics.gravity;
            for (int i = 0; i < trajectoryPoints; i++)
            {
                float t = i * step;
                line.SetPosition(i, origin + velocity * t + 0.5f * g * t * t);
            }
        }

        void RestartScene()
        {
#if UNITY_EDITOR
            string path = SceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning("[BrickNBreak] Save the scene first so R can reload it.");
                return;
            }
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
#endif
        }

        void OnGUI()
        {
            // power meter
            float w = 260f, h = 22f;
            var r = new Rect((Screen.width - w) / 2f, Screen.height - 60f, w, h);
            GUI.Box(r, GUIContent.none);
            float p = charging ? Mathf.PingPong(charge, 1f) : 0f;
            var old = GUI.color;
            GUI.color = Color.Lerp(Color.green, Color.red, p);
            GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, (w - 4) * p, h - 4), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(r.x, r.y - 22, 400, 22), $"Hold LMB: power   Wheel: lob {lobAngle:0}°   R: restart");
        }

        // ---------- input (works with both the old Input Manager and the new Input System) ----------
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static bool FirePressed()  => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        static bool FireHeld()     => Mouse.current != null && Mouse.current.leftButton.isPressed;
        static bool FireReleased() => Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
        static Vector3 MousePosition() => Mouse.current != null ? (Vector3)Mouse.current.position.ReadValue() : new Vector3(Screen.width / 2f, Screen.height / 2f);
        static float ScrollDelta() => Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
        static bool ResetPressed() => Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
        static bool FirePressed()  => Input.GetMouseButtonDown(0);
        static bool FireHeld()     => Input.GetMouseButton(0);
        static bool FireReleased() => Input.GetMouseButtonUp(0);
        static Vector3 MousePosition() => Input.mousePosition;
        static float ScrollDelta() => Input.mouseScrollDelta.y;
        static bool ResetPressed() => Input.GetKeyDown(KeyCode.R);
#endif
    }
}
