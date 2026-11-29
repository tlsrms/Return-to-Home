using UnityEngine;
using UnityEngine.UI;

namespace ReturnToEarth
{
    internal sealed class SurveyInstruments : MonoBehaviour
    {
        [SerializeField] private Text site, clock, cargo, contact;
        [SerializeField] private Image batteryFill, loadFill;

        public void Refresh(PlanetSurvey trip)
        {
            SalvageEconomy run = RunProgress.Economy;
            site.text = Catalog.Planets[run.Planet - 1];
            int seconds = Mathf.CeilToInt(trip.TimeLeft);
            clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
            cargo.text = $"{trip.Load.Load} / {trip.Load.Capacity} kg";
            batteryFill.rectTransform.localScale = new Vector3(trip.TimeLeft / trip.BatteryDuration, 1, 1);
            batteryFill.color = seconds <= 6 ? new Color32(255, 154, 118, 255) : new Color32(164, 221, 201, 255);
            loadFill.rectTransform.localScale = new Vector3((float)trip.Load.Load / trip.Load.Capacity, 1, 1);
            contact.text = trip.Contact;
        }
    }
}
