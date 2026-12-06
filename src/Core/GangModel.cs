using System;
using System.Collections.Generic;

namespace GangMod.Core
{
    // Shared data types. Every other system reads and writes these.
    // Keep this file stable: other sub-systems depend on these names.

    [Serializable]
    public class CrewMemberState
    {
        public string Name;
        public string Role;              // "Dealer", "Enforcer", "Lookout"
        public float Loyalty = 80f;      // 0..100
        public float DailyCut = 25f;
        public int UnavailableDays;      // >0 when injured or in jail
        public bool IsSnitch;            // true when turned federal informant
    }

    [Serializable]
    public class GangState
    {
        public string Id;
        public string Name;
        public string ColorHex;          // e.g. "#C0392B", full color picker
        public string Emblem = "[CROWN]";
        public bool IsPlayerGang;
        public int Members;
        public int Dealers;              // +$25/day bonus per dealer
        public int Enforcers;            // +12% turf war & ambush combat power per enforcer
        public int Lookouts;             // -5% exposure/raid risk per lookout (max 50%)
        public float Cash;
        public float DirtyCash;          // Unlaundered street cash; launder at Base/Safehouse
        public float Heat;               // 0..100 police heat
        public float Reputation;         // -100 (hostile) .. 100 (allied), with player for player gang; rival gangs use it toward player
        public float Aggression;         // 0..1, from config
        public List<string> DistrictIds = new List<string>();
        public List<string> SpotIds = new List<string>();
        public string SafehouseId;       // null if none
        public bool HasCustomBase;
        public float BasePosX;
        public float BasePosY;
        public float BasePosZ;
        public List<CrewMemberState> Crew = new List<CrewMemberState>();
        public Dictionary<string, float> RelationToGang = new Dictionary<string, float>(); // gangId -> -100..100
    }

    [Serializable]
    public class DistrictState
    {
        public string Id;                // matches a game area id
        public string DisplayName;
        public string OwnerGangId;       // null = unclaimed
        public List<string> SpotIds = new List<string>();
    }

    [Serializable]
    public class SpotState
    {
        public string Id;
        public string DistrictId;
        public string OwnerGangId;       // null = unclaimed
        public float IncomePerDay;
    }

    [Serializable]
    public class SafehouseState
    {
        public string Id;
        public string OwnerGangId;
        public bool Rented;
        public float WeeklyRent;
        public float StoredCash;
        public int StoredProduct;
    }

    [Serializable]
    public class GangSaveData
    {
        public int Version = 1;
        public bool GangBoardUnlocked;
        public bool FriendOfferDeclined;
        public bool TutorialCompleted;
        public List<GangState> Gangs = new List<GangState>();
        public List<DistrictState> Districts = new List<DistrictState>();
        public List<SpotState> Spots = new List<SpotState>();
        public List<SafehouseState> Safehouses = new List<SafehouseState>();
        public List<string> ActiveTruces = new List<string>(); // pairs of gang ids, "a|b"
        public List<string> StoryFlags = new List<string>();
        public string QuestsJson;         // serialised SideQuestSystem state; null until first save
    }

    public static class GangIds
    {
        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 8);
    }
}
