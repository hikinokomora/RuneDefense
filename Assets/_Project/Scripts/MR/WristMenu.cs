using RuneDefense.Runtime;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.MR
{
    /// <summary>
    /// Turn the left palm up and a small slate with the mana count appears above it, with the three spells as
    /// floating gems. Pinch a gem with the right hand to take the spell and release over the board, exactly
    /// like the stand by the board (which stays for controllers and the PC). The palm is "up" when the normal
    /// of the wrist–index–pinky triangle points to the sky; the panel turns to face the eyes.
    /// </summary>
    public sealed class WristMenu : MonoBehaviour
    {
        private const float ShowDelay = 0.12f;
        private const float HideDelay = 0.3f;
        private const float PalmUpDot = 0.55f;

        [SerializeField] private OVRHand hand;
        [SerializeField] private OVRSkeleton skeleton;
        [SerializeField] private Transform head;
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private SpellCaster caster;
        [SerializeField] private HandPlacer placer;

        /// <summary>Scripted tests: show the menu at this transform instead of the tracked palm.</summary>
        public static Transform TestAnchor { get; set; }

        private Transform _root;
        private TextMesh _mana;
        private SpellOrb[] _orbs;
        private Transform _wrist, _index, _pinky, _middle;
        private float _upTime, _downTime;
        private bool _visible;
        private int _shownMana = -1;

        public bool Visible => _visible;
        public SpellOrb[] Orbs => _orbs;

        private void Start()
        {
            if (runtime == null || caster == null) return;
            _root = new GameObject("WristMenu").transform;
            _root.SetParent(transform, false);

            var plaque = WorldUi.Plaque(_root, "WristMana", new Vector3(0f, -0.002f, -0.036f), new Vector2(0.075f, 0.03f), 0f);
            WorldUi.Label(plaque, "МАНА", new Vector3(0.022f, 0.001f, 0f), WorldUi.Small, TextAnchor.MiddleCenter, WorldUi.MutedText);
            _mana = WorldUi.Label(plaque, "", new Vector3(-0.012f, 0.001f, 0f), WorldUi.Large, TextAnchor.MiddleCenter, WorldUi.ManaInk);

            var spells = caster.Spells;
            _orbs = new SpellOrb[spells.Length];
            for (var i = 0; i < spells.Length; i++)
            {
                var go = new GameObject("WristOrb_" + i);
                go.transform.SetParent(_root, false);
                // Player's left is +X in this panel, as on the board.
                go.transform.localPosition = new Vector3((1 - i) * 0.032f, 0f, 0f);
                var orb = go.AddComponent<SpellOrb>();
                orb.Configure(spells[i], caster, runtime, true);
                _orbs[i] = orb;
            }

            if (placer != null) placer.RegisterOrbs(_orbs);
            _root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_root == null) return;
            var playing = runtime.State == GameRuntime.Flow.Playing;
            var position = Vector3.zero;
            var normal = Vector3.up;
            var up = playing && PalmUp(out position, out normal);
            var now = Time.time;
            if (up) { _downTime = now; if (_upTime <= 0f) _upTime = now; }
            else _upTime = 0f;

            var show = up && now - _upTime >= ShowDelay || _visible && playing && now - _downTime < HideDelay;
            if (show != _visible)
            {
                _visible = show;
                _root.gameObject.SetActive(show);
            }

            if (!_visible) return;
            if (up) Place(position, normal);
            var mana = runtime.Context != null ? runtime.Context.Economy.Mana : 0;
            if (mana != _shownMana)
            {
                _shownMana = mana;
                _mana.text = NumberText.Get(mana);
            }
        }

        // Above the palm, the panel's face (local +Y) toward the eyes, text upright.
        private void Place(Vector3 palm, Vector3 normal)
        {
            // The XR rig is switched off on the PC; then face the preview camera.
            var eye = head != null && head.gameObject.activeInHierarchy ? head.position
                : Camera.main != null ? Camera.main.transform.position : palm + Vector3.back;
            var position = palm + normal * 0.075f;
            var toEye = (eye - position).normalized;
            var down = Vector3.ProjectOnPlane(Vector3.down, toEye);
            if (down.sqrMagnitude < 1e-6f) down = Vector3.ProjectOnPlane(Vector3.forward, toEye);
            _root.SetPositionAndRotation(position, Quaternion.LookRotation(down.normalized, toEye));
            _root.localScale = Vector3.one;
        }

        private bool PalmUp(out Vector3 position, out Vector3 normal)
        {
            position = Vector3.zero;
            normal = Vector3.up;
            if (TestAnchor != null)
            {
                position = TestAnchor.position;
                normal = TestAnchor.up;
                return true;
            }

            if (hand == null || skeleton == null || !hand.IsTracked || !skeleton.IsDataValid) return false;
            if (_wrist == null && !FindBones()) return false;
            var a = _index.position - _wrist.position;
            var b = _pinky.position - _wrist.position;
            // Left hand: with the palm up the index lies to the left of the pinky, so a × b points to the sky.
            normal = Vector3.Cross(a, b).normalized;
            if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandRight) normal = -normal;
            position = (_wrist.position + _index.position + _pinky.position + _middle.position) * 0.25f;
            // Ignore the menu while this hand pinches (it is carrying or casting).
            if (hand.GetFingerIsPinching(OVRHand.HandFinger.Index)) return false;
            return Vector3.Dot(normal, Vector3.up) > PalmUpDot;
        }

        private bool FindBones()
        {
            var bones = skeleton.Bones;
            if (bones == null) return false;
            for (var i = 0; i < bones.Count; i++)
            {
                switch (bones[i].Id)
                {
                    case OVRSkeleton.BoneId.Hand_WristRoot: _wrist = bones[i].Transform; break;
                    case OVRSkeleton.BoneId.Hand_Index1: _index = bones[i].Transform; break;
                    case OVRSkeleton.BoneId.Hand_Pinky1: _pinky = bones[i].Transform; break;
                    case OVRSkeleton.BoneId.Hand_Middle1: _middle = bones[i].Transform; break;
                }
            }

            if (_wrist != null && _index != null && _pinky != null && _middle != null) return true;
            _wrist = null;
            return false;
        }
    }
}
