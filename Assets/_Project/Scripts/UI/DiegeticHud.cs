using RuneDefense.Gameplay.Waves;
using RuneDefense.MR;
using RuneDefense.Presentation;
using RuneDefense.Runtime;
using UnityEngine;

namespace RuneDefense.UI
{
    public sealed class DiegeticHud : MonoBehaviour
    {
        [SerializeField] private GameRuntime runtime;
        [SerializeField] private BoardView boardView;
        [SerializeField] private OVRHand[] hands = new OVRHand[2];
        [SerializeField] private OVRSkeleton[] skeletons = new OVRSkeleton[2];
        private readonly Transform[] _tips = new Transform[2];
        private TextMesh _wave, _mana, _health, _hint;
        private int _lastMana = -1, _lastHealth = -1, _lastWave = -1, _lastSeconds = -1;
        private bool _built;
        private string _lastHint;
        private HandPlacer _placer;
        private MaterialPropertyBlock _block;
        private Renderer[] _stones;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public void Build()
        {
            if (_built || runtime == null || runtime.Context == null || boardView.BoardSizeMeters <= 0) return;
            _built = true;
            _placer = runtime.GetComponentInChildren<HandPlacer>();
            _block = new MaterialPropertyBlock();
            WorldUi.Label(transform, "RUNE DEFENSE", new Vector3(0f, 0.022f, -0.35f), 0.015f);
            WorldUi.Label(transform, runtime.Context.Level.displayNameRu, new Vector3(0f, 0.022f, -0.38f), 0.009f);
            _wave = WorldUi.Label(transform, "", new Vector3(0f, 0.025f, -0.31f), 0.01f);
            _mana = WorldUi.Label(transform, "", new Vector3(-0.16f, 0.025f, 0.33f), 0.009f);
            _health = WorldUi.Label(transform, "", new Vector3(0.16f, 0.025f, 0.33f), 0.009f);
            _hint = WorldUi.Label(transform, "", new Vector3(0f, 0.025f, 0.57f), 0.008f);
            WorldUi.Button(transform, "Wave", "ВОЛНА", new Vector3(-0.12f, 0.015f, 0.51f), runtime.BeginWaves);
            WorldUi.Button(transform, "Pause", "ПАУЗА", new Vector3(0f, 0.015f, 0.51f), runtime.TogglePause);
            WorldUi.Button(transform, "Restart", "ЗАНОВО", new Vector3(0.12f, 0.015f, 0.51f), () => runtime.RestartLevel(runtime.LevelIndex));
            int unlocked = Mathf.Min(runtime.Library.Count, SaveService.UnlockedLevels);
            for (int i = 0; i < runtime.Library.Count; i++)
            {
                int index = i;
                bool available = index < unlocked;
                WorldUi.Button(transform, "Level" + i, available ? "УРОВЕНЬ " + (i + 1) : "ЗАКРЫТО", new Vector3((i - 1) * 0.115f, 0.015f, -0.44f),
                    () => { if (available && (!runtime.HasStarted || runtime.IsPaused || runtime.IsGameOver)) runtime.RestartLevel(index); });
            }
            WorldUi.Button(transform, "Exit", "ВЫХОД", new Vector3(0.24f, 0.015f, 0.51f), () => Application.Quit());
            var shelf = runtime.GetComponentsInChildren<ShelfItem>();
            for (int i = 0; i < shelf.Length; i++)
            {
                var item = shelf[i];
                WorldUi.Label(item.transform, item.Definition.displayNameRu, new Vector3(0f, 0.016f, 0.055f), 0.006f);
                WorldUi.Label(item.transform, item.Definition.manaCost + " маны", new Vector3(0f, 0.016f, 0.075f), 0.006f);
            }
            _stones = new Renderer[10];
            var stoneMaterial = MaterialLibrary.Create("Mana", new Color(.2f,.8f,.85f), .25f);
            for (int i = 0; i < 10; i++)
            {
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ObjectUtility.Destroy(stone.GetComponent<Collider>());
                stone.transform.SetParent(transform, false);
                stone.transform.localPosition = new Vector3((i-4.5f)*.016f,.012f,.33f);
                stone.transform.localScale = Vector3.one * .009f;
                stone.transform.localRotation = Quaternion.Euler(0,45,0);
                _stones[i] = stone.GetComponent<Renderer>();
                _stones[i].sharedMaterial = stoneMaterial;
                _stones[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void Update() { if (!_built) Build(); Refresh(); FeedHands(); }
        public void Refresh()
        {
            if (!_built || runtime.Context == null) return;
            var c = runtime.Context;
            int mana = c.Economy.Mana;
            if (mana != _lastMana)
            {
                _lastMana = mana; _mana.text = "МАНА " + mana;
                for (int i = 0; i < _stones.Length; i++)
                {
                    _block.SetColor(ColorId, mana >= (i+1)*10 ? new Color(.25f,.9f,.95f) : new Color(.1f,.17f,.2f));
                    _stones[i].SetPropertyBlock(_block);
                }
            }
            int hp = c.Crystal != null ? c.Crystal.Hp : 0;
            if (hp != _lastHealth) { _lastHealth = hp; _health.text = "КРИСТАЛЛ " + hp; }
            int wave = c.Waves.CurrentWaveIndex;
            int seconds = c.Waves.State == WaveController.WaveState.Preparation ? Mathf.CeilToInt(c.Waves.PrepTimeLeft) : -1;
            if (wave != _lastWave || seconds != _lastSeconds)
            {
                _lastWave = wave; _lastSeconds = seconds;
                _wave.text = seconds >= 0 ? $"ВОЛНА {wave+1}/8  |  {seconds} с" : $"ВОЛНА {wave+1}/8";
            }
            string hint = runtime.IsGameOver ? "Выберите действие над кристаллом"
                : runtime.IsPaused ? "ПАУЗА — нажмите ещё раз, чтобы продолжить"
                : _placer != null && _placer.IsHolding ? "Отпустите над клеткой. Такой же защитник = улучшение"
                : !runtime.HasStarted ? "Возьмите фигурку щипком. Подготовьтесь и нажмите ВОЛНА"
                : "Руны над доской: треугольник / круг / молния / квадрат";
            if (hint != _lastHint) { _lastHint = hint; _hint.text = hint; }
        }

        private void FeedHands()
        {
            for (int i = 0; i < hands.Length; i++)
            {
                if (hands[i] == null || !hands[i].IsTracked || skeletons[i] == null || !skeletons[i].IsDataValid) continue;
                if (_tips[i] == null)
                {
                    var bones = skeletons[i].Bones;
                    for (int b = 0; b < bones.Count; b++)
                        if (bones[b].Id == OVRSkeleton.BoneId.Hand_IndexTip) _tips[i] = bones[b].Transform;
                }
                if (_tips[i] == null) continue;
                for (int b = 0; b < DiegeticButton.Active.Count; b++)
                    DiegeticButton.Active[b].CheckFingertip(_tips[i].position);
            }
        }
    }
}
