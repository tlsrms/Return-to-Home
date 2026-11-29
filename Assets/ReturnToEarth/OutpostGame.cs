using UnityEngine;
using UnityEngine.InputSystem;

namespace ReturnToEarth
{
    internal sealed class OutpostGame : MonoBehaviour
    {
        [SerializeField] private OutpostView dock;
        [SerializeField] private FlightDeck hud;
        [SerializeField] private FirstPersonView player;
        [SerializeField] private CharacterController walker;
        [SerializeField] private BoxCollider console;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chime;

        private SalvageEconomy economy;
        private int moving = -1, connecting = -1;

        private void Start()
        {
            if (!dock || !hud || !player || !walker || !console || !audioSource || !chime)
            {
                Debug.LogError("Incomplete outpost scene references.", this); enabled = false; return;
            }
            economy = RunProgress.Economy;
            dock.Initialize(economy);
            hud.Initialize(this, economy);
            player.Capture(true);
            if (RunProgress.LastReturnCount.HasValue)
            {
                int auto = RunProgress.LastAutoCount;
                hud.Notify($"회수 {RunProgress.LastReturnCount}개" + (auto > 0 ? $"   ·   자동 회수 {auto}개" : ""));
                audioSource.PlayOneShot(chime, .24f);
            }
        }

        private void Update()
        {
            if (economy.Launched) return;

            float dt = Time.deltaTime;
            RunProgress.Advance(dt);
            dock.Animate(RunProgress.SinceTick);
            hud.Refresh(dt);

            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool editing = moving >= 0 || connecting >= 0;
            if (keys?.tabKey.wasPressedThisFrame == true)
            {
                if (hud.ControlsOpen) Cancel();
                else OpenConsole();
                return;
            }
            if (keys?.escapeKey.wasPressedThisFrame == true)
            {
                if (hud.ControlsOpen || editing) Cancel();
                else
                {
                    ClearAim();
                    player.Capture(false);
                }
                return;
            }
            if (editing && mouse?.rightButton.wasPressedThisFrame == true) { Cancel(); return; }
            if (hud.ControlsOpen) return;

            bool clicked = mouse?.leftButton.wasPressedThisFrame == true;
            if (!player.Captured)
            {
                if (clicked) player.Capture(true);
                return;
            }

            walker.Move((player.ReadWalk() * 3.6f + Vector3.down * 2f) * dt);
            if (!Physics.Raycast(player.Aim, out RaycastHit hit, 4.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                ClearAim();
                return;
            }

            bool interact = clicked || keys?.eKey.wasPressedThisFrame == true;
            if (hit.collider == console && !editing)
            {
                dock.Highlight(-1, -1);
                hud.Aim("E  제어 콘솔");
                if (interact) OpenConsole();
                return;
            }
            if (!dock.Pick(hit, out int x, out int z)) { ClearAim(); return; }

            int hover = economy.At(x, z);
            dock.Highlight(moving >= 0 || hover >= 0 ? x : -1, z);
            hud.Aim(!editing && hover >= 0 ? "E  " + economy.Machines[hover].Name : "");
            if (!interact) return;
            if (moving >= 0)
            {
                if (!dock.RoomForStation(moving, x, z, walker.bounds)) { hud.Notify("배치할 칸에서 물러나세요"); return; }
                if (!economy.Move(moving, x, z)) { hud.Notify("배치 가능한 빈 칸을 선택하세요"); return; }
                dock.Rebuild(); Cancel();
            }
            else if (connecting >= 0)
            {
                if (hover < 0 || !economy.ToggleBelt(connecting, hover)) { hud.Notify("입출력 재료가 맞는 설비를 선택하세요"); return; }
                dock.Rebuild(); Cancel();
            }
            else if (hover >= 0)
            {
                ClearAim();
                hud.Inspect(hover);
                player.Capture(false);
            }
        }

        private void ClearAim()
        {
            dock.Highlight(-1, -1);
            hud.Aim("");
        }

        private void OpenConsole()
        {
            Cancel();
            hud.OpenConsole();
            player.Capture(false);
        }

        public void Cancel()
        {
            moving = connecting = -1;
            ClearAim();
            hud.Close();
            player.Capture(true);
        }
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
            if (!RunProgress.TryLoadScene(RunProgress.SurveyScene)) return;
            enabled = false;
        }
        public void Launch()
        {
            if (!economy.Launch()) return;
            hud.ShowEnding();
            ClearAim();
            player.Capture(false);
            audioSource.PlayOneShot(chime, .32f);
        }
        public void Restart()
        {
            if (!isActiveAndEnabled) return;
            if (!RunProgress.TryLoadScene(RunProgress.SurveyScene)) return;
            enabled = false;
            RunProgress.Reset();
        }
    }
}
