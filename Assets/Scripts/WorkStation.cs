using UnityEngine;

namespace ReturnToHome
{
    public sealed class WorkStation : MonoBehaviour
    {
        public Facility kind;
        public int floor;
        public GameObject machine, blueprint, connection;
        public void Show(bool installed)
        {
            if(machine) machine.SetActive(installed);
            if(blueprint) blueprint.SetActive(!installed);
            if(connection) connection.SetActive(installed);
        }
    }
}
