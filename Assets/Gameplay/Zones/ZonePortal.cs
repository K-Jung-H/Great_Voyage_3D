using UnityEngine;

namespace GreatVoyage.Zones
{
    // Explicit local trigger volume avoids requiring a new physics controller on the player.
    public sealed class ZonePortal : MonoBehaviour
    {
        public enum Activation { Interact, Trigger }
        [SerializeField] private Activation activation;
        [SerializeField] private Bounds triggerBounds=new(Vector3.zero,new Vector3(2,2,2));
        [SerializeField] private string destinationId;
        [SerializeField] private Vector3 arrival;
        [SerializeField] private Vector3 facing=Vector3.forward;
        [SerializeField] private float lockSeconds=.35f;
        private ZoneSceneLoader loader;
        private SimulationZone zone;
        private bool mustExit;
        public void Configure(Activation mode,string target,Vector3 position,Vector3 direction)
        { activation=mode; destinationId=target; arrival=position; facing=direction; }
        public void Bind(ZoneSceneLoader owner,SimulationZone source) { loader=owner; zone=source; mustExit=false; }
        private void Update()
        {
            if(!loader || !loader.Ready) return;
            bool inside=triggerBounds.Contains(transform.InverseTransformPoint(loader.Player.position));
            if(!inside) { mustExit=false; return; }
            if(loader.CurrentZoneId!=zone.Id) return;
            if(loader.PlayerInput.TransitionLocked) { mustExit=true; return; }
            if(mustExit) return;
            if(activation==Activation.Interact && !loader.PlayerInput.InteractPressed) return;
            if(loader.TryTransition(destinationId,arrival,facing,lockSeconds)) mustExit=true;
        }
    }
}
