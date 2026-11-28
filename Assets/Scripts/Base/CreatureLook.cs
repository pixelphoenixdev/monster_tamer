using CreatureGame.Creatures;
using UnityEngine;

namespace CreatureGame.Base
{
    /// <summary>
    /// How the raised creature looks outside battle: its form's sprite and colour, sized by life
    /// stage, dimmed while asleep. Shared by the base avatar and the companion in the world.
    /// </summary>
    public static class CreatureLook
    {
        public static void Apply(SpriteRenderer body, CreatureState creature, Sprite eggSprite, Color eggColor)
        {
            bool egg = creature.Stage == LifeStage.Egg;
            var species = creature.Species;

            body.sprite = egg || species == null || species.Sprite == null ? eggSprite : species.Sprite;
            var color = egg || species == null ? eggColor : species.Color;
            if (creature.IsAsleep)
                color *= new Color(0.6f, 0.6f, 0.75f);
            else if (creature.IsInjured)
                color = Color.Lerp(color, new Color(0.85f, 0.35f, 0.35f), 0.35f);
            body.color = color;

            float size = creature.Stage switch
            {
                LifeStage.Egg => 0.35f,
                LifeStage.Juvenile => 0.45f,
                LifeStage.Adult => 0.6f,
                _ => 0.7f,
            };
            body.transform.localScale = new Vector3(size, size, 1f);
        }
    }
}
