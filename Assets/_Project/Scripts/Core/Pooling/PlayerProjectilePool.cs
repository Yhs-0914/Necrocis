using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public class PlayerProjectilePool : MonoBehaviour
    {
        public static PlayerProjectilePool Instance;

        [SerializeField] private GameObject objectToPool;
        [SerializeField, Min(1), Tooltip("Projectiles created when the pool starts.")]
        private int amountToPool = 25;
        [SerializeField, Min(1), Tooltip("Maximum projectiles retained across scenes in one session.")]
        private int maxCapacity = 66;

        internal sealed class Slot
        {
            internal readonly GameObject Object;
            internal ulong Ticket;
            internal bool Reserved;
            internal Slot(GameObject obj) { Object = obj; }
        }

        // A copy of an older handle cannot release a later reservation of the same slot.
        public readonly struct Rental : IDisposable
        {
            private readonly PlayerProjectilePool pool;
            private readonly Slot slot;
            private readonly ulong ticket;
            internal Rental(PlayerProjectilePool pool, Slot slot)
            {
                this.pool = pool;
                this.slot = slot;
                ticket = ++slot.Ticket;
                slot.Reserved = true;
                pool.ReservedCount++;
            }

            public GameObject Object => slot != null && slot.Reserved && slot.Ticket == ticket ? slot.Object : null;
            public void Dispose()
            {
                if (slot == null || !slot.Reserved || slot.Ticket != ticket) return;
                slot.Reserved = false;
                pool.ReservedCount--;
            }
        }

        private List<Slot> slots;
        private readonly HashSet<GameObject> returning = new HashSet<GameObject>();
        private bool initialized, initializing;
        private int creating;
        private string initializationError;
        public GameObject PooledPrefab => objectToPool;
        public bool IsPrefabAssigned => objectToPool != null;
        public int PooledCount => slots?.Count ?? 0;
        public int MaxCapacity => maxCapacity;
        public int ReservedCount { get; private set; }
        public long CapacityRejectedProjectiles { get; private set; }
        public int InactiveCount
        {
            get
            {
                int count = 0;
                if (slots != null)
                    foreach (var slot in slots) if (IsAvailable(slot)) count++;
                return count;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializePool();
        }

        private void OnEnable() { if (Instance == this && !initialized) InitializePool(); }
        private void Start() { if (!initialized && Instance == this) InitializePool(); }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private bool InitializePool()
        {
            if (initialized) return true;
            if (initializing) return false;
            string error = objectToPool == null ? "objectToPool prefab is missing"
                : amountToPool < 1 || maxCapacity < amountToPool ? "expected 1 <= initial capacity <= maximum capacity"
                : null;
            if (error != null)
            {
                if (error != initializationError) Debug.LogError("[PlayerProjectilePool] " + error, this);
                initializationError = error;
                return false;
            }

            initializing = true;
            try
            {
                slots ??= new List<Slot>(amountToPool);
                while (slots.Count < amountToPool) CreateSlot();
                initialized = true;
                initializationError = null;
                return true;
            }
            finally { initializing = false; }
        }

        private Slot CreateSlot()
        {
            // Awake/OnEnable of an active prefab can run inside Instantiate.
            creating++;
            try
            {
                GameObject obj = Instantiate(objectToPool, transform);
                obj.SetActive(false);
                obj.name = $"{objectToPool.name}_Pooled_{slots.Count}";
                var slot = new Slot(obj);
                slots.Add(slot);
                return slot;
            }
            finally { creating--; }
        }

        private bool IsAvailable(Slot slot) => !slot.Reserved && slot.Object != null &&
            !slot.Object.activeSelf && !returning.Contains(slot.Object);

        private Slot FindAvailableOrGrow()
        {
            foreach (var candidate in slots)
                if (IsAvailable(candidate)) return candidate;

            // Destroyed children are unusual. Reclaim their entries on the growth path only.
            if (slots.Count + creating >= maxCapacity)
                slots.RemoveAll(slot => slot.Object == null && !slot.Reserved);
            if (slots.Count + creating >= maxCapacity) return null;
            return CreateSlot();
        }

        public bool TryRent(out Rental rental)
        {
            rental = default;
            if (!isActiveAndEnabled || !InitializePool()) return false;
            var slot = FindAvailableOrGrow();
            if (slot == null) { CapacityRejectedProjectiles++; return false; }
            rental = new Rental(this, slot);
            return true;
        }

        public bool TryRentPair(out Rental first, out Rental second)
        {
            second = default;
            long rejectedBefore = CapacityRejectedProjectiles;
            if (!TryRent(out first))
            {
                if (CapacityRejectedProjectiles != rejectedBefore) CapacityRejectedProjectiles++;
                return false;
            }
            try
            {
                if (TryRent(out second)) return true;
                CapacityRejectedProjectiles++;
                return false;
            }
            finally
            {
                if (second.Object == null) first.Dispose();
            }
        }
        
        public void ReturnProjectile(GameObject obj)
        {
            if (obj == null || !obj.activeSelf || !returning.Add(obj)) return;
            try { obj.SetActive(false); }
            finally { returning.Remove(obj); }
        }

        public string GetDebugStatus() => initializationError ?? (!initialized ? "pool is not initialized"
            : !isActiveAndEnabled ? "pool is disabled"
            : InactiveCount == 0 && PooledCount >= maxCapacity ? "projectile capacity reached" : "pool is ready");
    }
}
