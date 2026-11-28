using UnityEngine;

namespace CreatureGame.World
{
    /// <summary>A find standing in the zone, harvested by walking up to it.</summary>
    public class ResourceNode : MonoBehaviour
    {
        SpriteRenderer body;

        public ResourceNodeDefinition Definition { get; private set; }
        public bool Harvested { get; private set; }

        public void Setup(ResourceNodeDefinition definition, Vector2 position)
        {
            Definition = definition;
            Harvested = false;
            transform.position = position;

            if (body == null)
                body = gameObject.AddComponent<SpriteRenderer>();
            body.sprite = definition.Sprite;
            body.color = definition.Color;
            body.sortingOrder = 5;
            gameObject.SetActive(true);
            name = definition.DisplayName;
        }

        public void MarkHarvested()
        {
            Harvested = true;
            gameObject.SetActive(false);
        }

        public float DistanceTo(Vector2 point) => Vector2.Distance(transform.position, point);
    }
}
