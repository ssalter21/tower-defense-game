using System;

namespace Sim
{
    public readonly struct LeakedBody
    {
        internal LeakedBody(int id, int orderIndex, bool raised, int health, int maxHealth)
        {
            Id = id;
            OrderIndex = orderIndex;
            Raised = raised;
            Health = health;
            MaxHealth = maxHealth;
        }

        public int Id { get; }

        public int OrderIndex { get; }

        public bool Raised { get; }

        public int Health { get; }

        public int MaxHealth { get; }

        public int CostAt(int price) => Cost(price, Health, MaxHealth);

        public static int Cost(int price, int health, int maxHealth)
        {
            if (price < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(price), price, "A price is never negative.");
            }

            if (maxHealth <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHealth), maxHealth, "A body that walks has a pool.");
            }

            long left = health < 0 ? 0 : health > maxHealth ? maxHealth : health;

            return (int)(((long)price * left + maxHealth - 1) / maxHealth);
        }
    }
}
