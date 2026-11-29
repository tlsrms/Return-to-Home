using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ReturnToEarth
{
    internal sealed class OutpostGame : MonoBehaviour
    {
        [SerializeField] private OutpostView dock;
        [SerializeField] private FlightDeck hud;
        [SerializeField] private Camera view;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chime;

        private SalvageEconomy economy;
        private int moving = -1, connecting = -1;
        private float launchTime;

        private void Start()
        {
            if (!dock || !hud || !view || !audioSource || !chime)
            {
                Debug.LogError("Incomplete outpost scene references.", this); enabled = false; return;
            }
            economy = RunProgress.Economy;
            dock.Initialize(economy);
            hud.Initialize(this, economy);
            if (RunProgress.LastReturnCount.HasValue)
            {
                int auto = RunProgress.LastAutoCount;
                hud.Notify($"회수 {RunProgress.LastReturnCount}개" + (auto > 0 ? $"   ·   자동 회수 {auto}개" : ""));
                audioSource.PlayOneShot(chime, .24f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            view.orthographicSize = Mathf.Max(4.9f, 7.7f / view.aspect);
            if (economy.Launched)
            {
                launchTime += dt; dock.Lander.localPosition += Vector3.up * Mathf.Min(launchTime * 2, 8) * dt; return;
            }
            RunProgress.Advance(dt);
            dock.Animate(dt, RunProgress.SinceTick);
            Mouse mouse = Mouse.current;
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                (mouse != null && mouse.rightButton.wasPressedThisFrame)) Cancel();
            hud.Refresh(dt);
            if (mouse == null || hud.WindowOpen || hud.OverUI(mouse.position.ReadValue()) ||
                !dock.Pick(view, mouse.position.ReadValue(), out int x, out int z))
            {
                dock.Highlight(-1, -1); return;
            }
            int hover = economy.At(x, z);
            dock.Highlight(moving >= 0 || hover >= 0 ? x : -1, z);
            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (moving >= 0)
            {
                if (!economy.Move(moving, x, z)) { hud.Notify("배치 가능한 빈 칸을 선택하세요"); return; }
                dock.Rebuild(); Cancel();
            }
            else if (connecting >= 0)
            {
                if (hover < 0 || !economy.ToggleBelt(connecting, hover)) { hud.Notify("입출력 재료가 맞는 설비를 선택하세요"); return; }
                dock.Rebuild(); Cancel();
            }
            else if (hover >= 0) hud.Inspect(hover);
        }
        public void Cancel() { moving = connecting = -1; hud.Close(); }
        public void Place(int slot) { Cancel(); moving = slot; hud.Hint("배치할 칸 선택"); }
        public void Link(int slot) { Cancel(); connecting = slot; hud.Hint("연결하거나 분리할 설비 선택"); }
        public void Pack(int slot)
        {
            if (!economy.Pack(slot)) return;
            dock.Rebuild(); Cancel();
        }
        public void Rebuild() => dock.Rebuild();
        public void Depart()
        {
            if (!isActiveAndEnabled || economy.Launched) return;
            enabled = false; SceneManager.LoadScene(RunProgress.SurveyScene);
        }
        public void Launch()
        {
            if (!economy.Launch()) return;
            hud.ShowEnding(); dock.Highlight(-1, -1); audioSource.PlayOneShot(chime, .32f);
        }
        public void Restart()
        {
            if (!isActiveAndEnabled) return;
            enabled = false; RunProgress.Reset(); SceneManager.LoadScene(RunProgress.SurveyScene);
        }
    }
}
