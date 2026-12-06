using GangMod.Core;
using GangMod.Systems;

namespace GangMod.Patches
{
    // Safehouse designation, cash/product storage, defense bonus, and weekly rent.
    // HOOK: attach Designate to the game's building ownership/rental API and the player's
    //       interaction prompt ("Set as Gang Safehouse") shown on owned/rented properties.
    // HOOK: call ChargeWeeklyRent from the game's weekly-tick event (e.g. rent day callback).
    public static class SafehousePatch
    {
        // --------------------------------------------------------------------- helpers

        /// <summary>
        /// Finds the SafehouseState matching <paramref name="id"/>, or null.
        /// </summary>
        private static SafehouseState GetSafehouse(string id)
        {
            if (id == null) return null;
            foreach (var sh in GangManager.Data.Safehouses)
                if (sh.Id == id) return sh;
            return null;
        }

        // --------------------------------------------------------------------- designation

        /// <summary>
        /// Designates the building with <paramref name="buildingId"/> as the player gang's
        /// safehouse.  Any previously designated safehouse is replaced (its SafehouseState is
        /// removed and SafehouseId is cleared first).
        /// Returns false when no player gang exists.
        /// </summary>
        // HOOK: call from the game's building interaction menu when the player selects
        //       "Set as Gang Safehouse" on a property they own or rent.
        //       Pass the game's building/property id, whether the property is rented, and the
        //       weekly rent amount from the game's property-rent API.
        public static bool Designate(string buildingId, bool rented, float weeklyRent)
        {
            return SafeRunner.Run<bool>("SafehousePatch.Designate", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null) return false;

                // Remove the old safehouse entry if one exists.
                if (gang.SafehouseId != null)
                {
                    for (int i = GangManager.Data.Safehouses.Count - 1; i >= 0; i--)
                    {
                        if (GangManager.Data.Safehouses[i].Id == gang.SafehouseId)
                        {
                            GangManager.Data.Safehouses.RemoveAt(i);
                            break;
                        }
                    }
                    gang.SafehouseId = null;
                }

                // Create and register the new safehouse.
                var safehouse = new SafehouseState
                {
                    Id           = buildingId,
                    OwnerGangId  = gang.Id,
                    Rented       = rented,
                    WeeklyRent   = rented ? weeklyRent : 0f,
                    StoredCash   = 0f,
                    StoredProduct = 0,
                };
                GangManager.Data.Safehouses.Add(safehouse);
                gang.SafehouseId = buildingId;
                return true;
            }, false);
        }

        // --------------------------------------------------------------------- cash storage

        /// <summary>
        /// Moves <paramref name="amount"/> from the player gang's Cash into the safehouse's
        /// StoredCash.  Returns false if the gang has insufficient cash or no safehouse.
        /// </summary>
        public static bool StoreCash(float amount)
        {
            return SafeRunner.Run<bool>("SafehousePatch.StoreCash", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null) return false;

                SafehouseState sh = GetSafehouse(gang.SafehouseId);
                if (sh == null) return false;
                if (amount <= 0f || gang.Cash < amount) return false;

                gang.Cash      -= amount;
                sh.StoredCash  += amount;
                return true;
            }, false);
        }

        /// <summary>
        /// Moves <paramref name="amount"/> from the safehouse's StoredCash back into the
        /// player gang's Cash.  Returns false if the safehouse holds less than requested
        /// or no safehouse exists.
        /// </summary>
        public static bool WithdrawCash(float amount)
        {
            return SafeRunner.Run<bool>("SafehousePatch.WithdrawCash", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null) return false;

                SafehouseState sh = GetSafehouse(gang.SafehouseId);
                if (sh == null) return false;
                if (amount <= 0f || sh.StoredCash < amount) return false;

                sh.StoredCash -= amount;
                gang.Cash     += amount;
                return true;
            }, false);
        }

        // --------------------------------------------------------------------- product storage

        /// <summary>
        /// Moves <paramref name="amount"/> units from the player gang (caller is expected to
        /// deduct from the player's inventory before calling) into the safehouse's
        /// StoredProduct.  Returns false if no safehouse exists.
        /// </summary>
        // HOOK: deduct from the player's in-game inventory before or after calling this,
        //       using the game's inventory/product API.
        public static bool StoreProduct(int amount)
        {
            return SafeRunner.Run<bool>("SafehousePatch.StoreProduct", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null) return false;

                SafehouseState sh = GetSafehouse(gang.SafehouseId);
                if (sh == null) return false;
                if (amount <= 0) return false;

                sh.StoredProduct += amount;
                return true;
            }, false);
        }

        /// <summary>
        /// Withdraws <paramref name="amount"/> units of product from the safehouse.
        /// Returns false if the safehouse holds less than requested or no safehouse exists.
        /// </summary>
        // HOOK: add the withdrawn units to the player's in-game inventory after calling this,
        //       using the game's inventory/product API.
        public static bool WithdrawProduct(int amount)
        {
            return SafeRunner.Run<bool>("SafehousePatch.WithdrawProduct", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null) return false;

                SafehouseState sh = GetSafehouse(gang.SafehouseId);
                if (sh == null) return false;
                if (amount <= 0 || sh.StoredProduct < amount) return false;

                sh.StoredProduct -= amount;
                return true;
            }, false);
        }

        // --------------------------------------------------------------------- defense bonus

        /// <summary>
        /// Returns the config defense bonus when the player gang has a safehouse, otherwise 0.
        /// </summary>
        public static float DefenseBonus()
        {
            return SafeRunner.Run<float>("SafehousePatch.DefenseBonus", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null || gang.SafehouseId == null) return 0f;

                SafehouseState sh = GetSafehouse(gang.SafehouseId);
                if (sh == null) return 0f;

                return GangManager.Config.Safehouse.DefenseBonus;
            }, 0f);
        }

        // --------------------------------------------------------------------- weekly rent

        /// <summary>
        /// Charges the player gang the safehouse's WeeklyRent when it is rented.
        /// If the gang cannot cover the rent, the safehouse is cleared (SafehouseId set to null
        /// and the SafehouseState removed) and the full amount owed is returned.
        /// Returns 0 when there is no rented safehouse or the gang has no safehouse at all.
        /// </summary>
        // HOOK: call from the game's weekly rent-day event / day-tick hook so rent is
        //       collected on the same schedule as the game's other property costs.
        public static float ChargeWeeklyRent()
        {
            return SafeRunner.Run<float>("SafehousePatch.ChargeWeeklyRent", () =>
            {
                GangState gang = GangManager.GetPlayerGang();
                if (gang == null || gang.SafehouseId == null) return 0f;

                SafehouseState sh = GetSafehouse(gang.SafehouseId);
                if (sh == null) return 0f;
                if (!sh.Rented || sh.WeeklyRent <= 0f) return 0f;

                float rent = sh.WeeklyRent;

                if (gang.Cash < rent)
                {
                    // Can't pay — record the amount owed, then evict.
                    float owed = rent;

                    for (int i = GangManager.Data.Safehouses.Count - 1; i >= 0; i--)
                    {
                        if (GangManager.Data.Safehouses[i].Id == gang.SafehouseId)
                        {
                            GangManager.Data.Safehouses.RemoveAt(i);
                            break;
                        }
                    }
                    gang.SafehouseId = null;

                    return owed;
                }

                gang.Cash -= rent;
                return rent;
            }, 0f);
        }
    }
}
