using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ReturnToEarth
{
    public sealed class ReturnToEarthGame : MonoBehaviour
    {
        [SerializeField] private PlanetSurvey survey;
        [SerializeField] private SurveyInstruments hud;
        [SerializeField] private Camera view;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip chime;

        private float hudTime;

        private void Start()
        {
            if (survey == null || hud == null || view == null || audioSource == null || chime == null)
            {
                Debug.LogError("The survey scene is missing a controller reference.", this);
                enabled = false;
                return;
            }

            survey.Depart(RunProgress.Economy, RunProgress.StartTrip());
            hud.Refresh(survey);
            Frame();
        }

        private void Frame() => view.orthographicSize = Mathf.Max(4.55f, 4.2f / view.aspect) + .52f * survey.ToolIndex;

        private void Update()
        {
            float dt = Time.deltaTime;
            Frame();
            RunProgress.Advance(dt);

            Keyboard keys = Keyboard.current;
            Vector2 move = Vector2.zero;
            if (keys != null)
            {
                move.x = keys.dKey.ReadValue() - keys.aKey.ReadValue();
                move.y = keys.wKey.ReadValue() - keys.sKey.ReadValue();
            }

            int before = survey.Load.Count;
            survey.Advance(Vector2.ClampMagnitude(move, 1), dt);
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
            enabled = false;
            RunProgress.Unload(survey.Load);
            SceneManager.LoadScene(RunProgress.OutpostScene);
        }
    }
}
