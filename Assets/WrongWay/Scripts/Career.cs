using UnityEngine;

namespace WrongWay
{
    // Provisional tuning. The documents specify the starting speed and relative progression.
    internal static class Career
    {
        internal static readonly (string crop, int seconds, int fee)[] Orders =
        {
            ("CARROTS",150,100), ("APPLES",145,120), ("TOMATOES",135,140),
            ("PEARS",130,160), ("POTATOES",125,180), ("PLUMS",120,200)
        };
        internal static readonly (string name,int speed,int torque,int stage,int cost)[] Cars =
        {
            ("FARM",60,560,0,0), ("SPORT",80,700,1,100), ("RALLY",100,850,3,300)
        };
        internal static readonly (string name,int cost)[] Improvements =
        {
            ("VEGETABLE BEDS",120), ("FRUIT ORCHARD",220)
        };

#if PAIR_CHECK
        const string SaveKey = "WrongWay.QA.Career";
#else
        const string SaveKey = "WrongWay.Career.v1";
#endif
        [System.Serializable]
        sealed class Profile
        {
            public int money, unlocked, selected, farm;
            public int owned = 1;
        }

        static Profile profile = Load();
        static Profile Load()
        {
            var json = PlayerPrefs.GetString(SaveKey,"");
            if (string.IsNullOrEmpty(json)) return new Profile();
            try { return JsonUtility.FromJson<Profile>(json) ?? new Profile(); }
            catch (System.ArgumentException) { return new Profile(); }
        }

        static void Save()
        {
            PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(profile));
            PlayerPrefs.Save();
        }

        internal static int Money => profile.money;
        internal static int Farm => profile.farm;
        internal static int Selected => profile.selected;
        internal static int Unlocked => profile.unlocked;
        internal static bool Owned(int car) => (profile.owned & (1<<car)) != 0;
        internal static int Vehicle { get; set; }
        internal static int Limit => Orders[RallyStage.Index].seconds;
        internal static string Crop => Orders[RallyStage.Index].crop;
        internal static int Payment(float time)
        {
            int fee = Orders[RallyStage.Index].fee;
            return time >= Limit ? 0 : fee + Mathf.FloorToInt(fee*Mathf.Clamp01(1-time/Limit));
        }

        internal static string Complete(float time)
        {
            int earned = Payment(time);
            if (earned <= 0) return "";
            profile.money += earned;
            var notice = "";
            if (RallyStage.Index == Unlocked && Unlocked+1 < RallyStage.All.Length)
            {
                profile.unlocked++;
                notice = "OPEN   " + RallyStage.All[Unlocked].Name;
                foreach(var car in Cars)
                    if(car.stage == Unlocked) notice += "   /   " + car.name + " CAR";
            }
            Save();
            return notice;
        }

        internal static bool Choose(int index)
        {
            if (index < 0 || index >= Cars.Length || Cars[index].stage > Unlocked) return false;
            if (!Owned(index))
            {
                if (Money < Cars[index].cost) return false;
                profile.money -= Cars[index].cost;
                profile.owned |= 1<<index;
            }
            profile.selected = index;
            Save();
            return true;
        }

        internal static bool Expand()
        {
            if (Farm >= Improvements.Length || Money < Improvements[Farm].cost) return false;
            profile.money -= Improvements[Farm].cost;
            profile.farm++;
            Save();
            return true;
        }

#if PAIR_CHECK
        internal static void TestReset() { profile = new Profile(); Save(); }
        internal static void TestReload() => profile = Load();
#endif
    }
}
