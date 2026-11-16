using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.MR.Gestures
{
    /// <summary>
    /// Draws a rune in the air while pinching: captures the index fingertip trajectory,
    /// projects it onto a plane through the hand and recognizes it with the $1 recognizer.
    /// </summary>
    public sealed class RuneSummonGesture : MonoBehaviour
    {
        [Header("Tracking")]
        [SerializeField] private OVRHand hand;
        [SerializeField] private OVRSkeleton skeleton;

        [Header("Stroke")]
        [Tooltip("Minimum distance between recorded points, meters.")]
        [SerializeField] private float minPointDistance = 0.012f;
        [Tooltip("Shortest accepted stroke, meters.")]
        [SerializeField] private float minStrokeLength = 0.08f;
        [SerializeField] private int maxPoints = 96;

        [Header("Recognition")]
        [Range(0.5f, 0.99f)]
        [SerializeField] private float minScore = 0.72f;

        /// <summary>Rune name (see RuneTemplates constants) and confidence.</summary>
        public event Action<string, float> RuneRecognized;

        /// <summary>Fired when a stroke finished but nothing matched.</summary>
        public event Action<float> RuneRejected;

        public bool IsDrawing { get; private set; }
        public IReadOnlyList<Vector2> StrokePoints => _points;

        private readonly UnistrokeRecognizer _recognizer = new UnistrokeRecognizer();
        private readonly List<Vector2> _points = new List<Vector2>(96);

        private Transform _indexTip;
        private Vector3 _planeOrigin;
        private Vector3 _planeNormal;
        private float _strokeLength;
        private float _lastScore;

        private void Awake()
        {
            RuneTemplates.RegisterAll(_recognizer);
        }

        private void Start()
        {
            ResolveIndexTip();
        }

        private void Update()
        {
            if (hand == null) return;

            var pinching = hand.IsTracked && hand.GetFingerIsPinching(OVRHand.HandFinger.Index);

            if (pinching && !IsDrawing) BeginStroke();
            else if (pinching && IsDrawing) AddPoint();
            else if (!pinching && IsDrawing) EndStroke();
        }

        private void ResolveIndexTip()
        {
            if (skeleton == null || _indexTip != null) return;
            if (!skeleton.IsInitialized && !skeleton.IsDataValid) return;

            var bones = skeleton.Bones;
            if (bones == null) return;

            for (var i = 0; i < bones.Count; i++)
            {
                if (bones[i].Id != OVRSkeleton.BoneId.Hand_IndexTip) continue;
                _indexTip = bones[i].Transform;
                break;
            }
        }

        private void BeginStroke()
        {
            if (_indexTip == null) ResolveIndexTip();
            if (_indexTip == null) return;

            var cameraTransform = Camera.main != null ? Camera.main.transform : null;
            _planeNormal = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            _planeOrigin = _indexTip.position;

            _points.Clear();
            _points.Add(Project(_indexTip.position));
            _strokeLength = 0f;
            IsDrawing = true;
        }

        private void AddPoint()
        {
            if (_indexTip == null) return;

            var projected = Project(_indexTip.position);
            var last = _points[_points.Count - 1];
            var distance = Vector2.Distance(last, projected);
            if (distance < minPointDistance) return;

            if (_points.Count >= maxPoints)
            {
                EndStroke();
                return;
            }

            _points.Add(projected);
            _strokeLength += distance;
        }

        private Vector2 Project(Vector3 world)
        {
            var offset = world - _planeOrigin;
            var onPlane = offset - _planeNormal * Vector3.Dot(offset, _planeNormal);

            // Build a stable 2D basis on the plane using the world up projected onto it.
            var up = Vector3.ProjectOnPlane(Vector3.up, _planeNormal);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.ProjectOnPlane(Vector3.forward, _planeNormal);
            up.Normalize();
            var right = Vector3.Cross(up, _planeNormal).normalized;

            return new Vector2(Vector3.Dot(onPlane, right), Vector3.Dot(onPlane, up));
        }

        private void EndStroke()
        {
            IsDrawing = false;

            if (_points.Count < 6 || _strokeLength < minStrokeLength)
            {
                _points.Clear();
                return;
            }

            if (_recognizer.TryRecognize(_points, minScore, out var name, out var score))
            {
                _lastScore = score;
                RuneRecognized?.Invoke(name, score);
            }
            else
            {
                RuneRejected?.Invoke(_lastScore);
            }

            _points.Clear();
        }

        /// <summary>For tests and the debug input: feed a rune by name as if it was drawn.</summary>
        public void SimulateRune(string name, float score = 0.9f)
        {
            RuneRecognized?.Invoke(name, score);
        }
    }
}
