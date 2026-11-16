using System.Collections.Generic;
using RuneDefense.MR;
using RuneDefense.MR.Gestures;
using RuneDefense.Presentation;
using RuneDefense.UI;
using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Desktop stand-in for hand tracking, so the interaction layer can be exercised without a
    /// headset: the mouse becomes a fingertip on the board plane, left button becomes a pinch.
    /// Keys 1-4 draw the four runes, Tab toggles direct placement, F1 prints help.
    /// Disabled automatically on device.
    /// </summary>
    public sealed class DesktopHandDriver : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private HandPlacer placer;
        [SerializeField] private RuneSummonGesture gesture;

        [Tooltip("Height above the board surface used as the fingertip plane.")]
        [SerializeField] private float planeOffset = 0.004f;

        private readonly List<DiegeticButton> _buttons = new List<DiegeticButton>(8);
        private bool _pinching;
        private float _buttonsRefreshTime;

        private void Awake()
        {
            if (Application.platform == RuntimePlatform.Android)
            {
                gameObject.SetActive(false);
                return;
            }

            if (targetCamera == null) targetCamera = Camera.main;
            if (boardView == null) boardView = FindAnyObjectByType<BoardView>();
            if (placer == null) placer = FindAnyObjectByType<HandPlacer>();
            if (gesture == null) gesture = FindAnyObjectByType<RuneSummonGesture>();

            Debug.Log($"[DesktopInput] active: camera={(targetCamera != null ? targetCamera.name : "none")} " +
                      $"board={(boardView != null)} placer={(placer != null)}");
        }

        private void Update()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null || boardView == null) return;

            if (Time.unscaledTime >= _buttonsRefreshTime)
            {
                _buttonsRefreshTime = Time.unscaledTime + 1f;
                _buttons.Clear();
                _buttons.AddRange(FindObjectsByType<DiegeticButton>(FindObjectsSortMode.None));
            }

            if (!TryGetBoardPoint(out var point)) return;

            FeedButtons(point);

            if (Input.GetKeyDown(KeyCode.Alpha1)) Summon(RuneTemplates.Archer);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Summon(RuneTemplates.Frost);
            if (Input.GetKeyDown(KeyCode.Alpha3)) Summon(RuneTemplates.Fire);
            if (Input.GetKeyDown(KeyCode.Alpha4)) Summon(RuneTemplates.Golem);
            if (Input.GetKeyDown(KeyCode.Escape)) placer?.CancelHold();

            if (Input.GetMouseButtonDown(0))
            {
                _pinching = true;
                placer?.DesktopPinchDown(point);
            }
            else if (_pinching && Input.GetMouseButton(0))
            {
                placer?.DesktopPinchMove(point);
            }
            else if (_pinching && Input.GetMouseButtonUp(0))
            {
                _pinching = false;
                placer?.DesktopPinchUp(point);
            }
        }

        private void Summon(string rune)
        {
            placer?.SummonByRune(rune);
        }

        private void FeedButtons(Vector3 point)
        {
            for (var i = 0; i < _buttons.Count; i++)
            {
                var button = _buttons[i];
                if (button == null) continue;
                button.CheckFingertip(point);
            }
        }

        private bool TryGetBoardPoint(out Vector3 point)
        {
            point = default;
            if (boardView == null) return false;

            var planeY = boardView.transform.position.y + planeOffset;
            var plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
            var ray = targetCamera.ScreenPointToRay(Input.mousePosition);
            if (!plane.Raycast(ray, out var distance)) return false;

            point = ray.GetPoint(distance);

            // Allow reaching the shelf and buttons that sit slightly off the board.
            var local = boardView.transform.InverseTransformPoint(point);
            var half = boardView.BoardSizeMeters * 0.5f;
            var inside = Mathf.Abs(local.x) < half + 0.12f && Mathf.Abs(local.z) < half + 0.16f;
            return inside;
        }
    }
}
