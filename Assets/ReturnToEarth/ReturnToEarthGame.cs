using UnityEngine;
using UnityEngine.InputSystem;

namespace ReturnToEarth
{
    public sealed class ReturnToEarthGame : MonoBehaviour
    {
        [SerializeField] private PlanetSurvey survey;
        [SerializeField] private SurveyInstruments hud;
        [SerializeField] private FirstPersonView player;
        [SerializeField] private RectTransform returnButton;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chime;

        private float hudTime;

        private void Start()
        {
            if (!survey || !hud || !player || !returnButton || !audioSource || !chime)
            {
                Debug.LogError("The survey scene is missing a controller reference.", this);
                enabled = false;
                return;
            }

            survey.Depart(RunProgress.Economy, RunProgress.StartTrip());
            hud.Refresh(survey);
            player.Capture(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            RunProgress.Advance(dt);

            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys?.escapeKey.wasPressedThisFrame == true) player.Capture(false);
            else if (!player.Captured && mouse != null && mouse.leftButton.wasPressedThisFrame &&
                !RectTransformUtility.RectangleContainsScreenPoint(returnButton, mouse.position.ReadValue()))
            {
                player.Capture(true);
            }

            int before = survey.Load.Count;
            survey.Advance(player.ReadWalk(), dt);
            if (survey.Load.Count > before)
            {
                audioSource.pitch = 1 + Mathf.Min(.65f, survey.Load.Load * .1f);
                audioSource.PlayOneShot(chime, .32f);
            }

            if (survey.TimeLeft <= 0 || survey.Load.Full || (keys != null && keys.eKey.wasPressedThisFrame))
            {
                ReturnToShip();
                return;
            }

            hudTime -= dt;
            if (hudTime <= 0 || survey.Load.Count != before)
            {
                hud.Refresh(survey);
                hudTime = .08f;
            }
        }

        public void ReturnToShip()
        {
            if (!isActiveAndEnabled || survey.Load == null) return;
            if (!RunProgress.TryLoadScene(RunProgress.OutpostScene)) return;
            enabled = false;
            player.Capture(false);
            RunProgress.Unload(survey.Load);
        }
    }
}
