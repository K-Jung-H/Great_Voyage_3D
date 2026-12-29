using UnityEngine;

namespace GreatVoyage.Movement
{
    public sealed class ActorSpriteView : MonoBehaviour
    {
        [SerializeField] private PlanarActor actor;
        [SerializeField] private Camera view;
        [SerializeField] private SpriteRenderer sprite;
        [SerializeField] private Sprite[] directions;
        public void Configure(PlanarActor owner, Camera camera, SpriteRenderer renderer, Sprite[] frames)
        { actor = owner; view = camera; sprite = renderer; directions = frames; }
        internal SpriteRenderer CreateVisual(PlanarActor owner, Color baseColor)
        {
            var visual = Instantiate(this, owner.transform, false);
            visual.actor = owner;
            visual.sprite.color = baseColor;
            return visual.sprite;
        }

        private void LateUpdate()
        {
            if (!actor || !view || !sprite || directions == null || directions.Length != 8) return;
            transform.rotation = Quaternion.LookRotation(view.transform.forward, view.transform.up);
            if (actor.Assignment is Grid.FishingStateMachine fishing)
                transform.rotation *= Quaternion.AngleAxis(fishing.Tilt(actor), Vector3.forward);
            Vector3 screen = view.transform.InverseTransformDirection(actor.Facing);
            int index = Mathf.RoundToInt(Mathf.Atan2(screen.x, screen.z) * Mathf.Rad2Deg / 45);
            sprite.sprite = directions[(index + 8) % 8];
        }
    }
}
