using UnityEngine;

namespace ReturnToHome
{
    public sealed class ReceivingHopper : MonoBehaviour
    {
        [SerializeField] Transform inlet;
        [SerializeField] AudioSource latch;
        [SerializeField, Min(.1f)] float unitsPerSecond = 18;
        public Transform Inlet => inlet;
        public void SetInlet(Transform mouth)
        {
            inlet=mouth;
            transform.position=mouth.position;
        }
        public float Receive(float available, float dt,float rate=1)
        {
            float amount = Mathf.Min(available,unitsPerSecond * rate * dt);
            if (amount > 0 && amount >= available && latch.clip) latch.Play();
            return amount;
        }
    }
}
