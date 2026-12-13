namespace GrannyChaos
{
    /// <summary>Every pickup effect. Order matters only for serialization; add new kinds at the end.</summary>
    public enum PowerKind
    {
        CarBuster = 0,      // thrown items blow cars up
        Shield = 1,         // absorbs car / thrown-item hits
        SpreadShot = 2,     // shotgun-style fan of thrown items
        SpeedBoost = 3,     // longer hops
        Magnet = 4,         // pulls pickups in
        SlowMo = 5,         // world slows down
        FreezeCurse = 6,    // the OTHER granny is frozen in place
        WildArrowCurse = 7, // the OTHER granny's aim arrow goes haywire
        ReverseCurse = 8    // the OTHER granny's controls are reversed
    }

    public enum ChaosEventKind
    {
        Blackout = 0,
        Fog = 1,
        WrongWay = 2,
        MonsterTrucks = 3,
        PickupRain = 4,
        HonkHour = 5,
        DiscoNight = 6
    }

    public enum DayNightMode
    {
        Cycle = 0,             // smooth day -> dusk -> night -> dawn inside every match
        AlternatingRounds = 1, // match 1 day, match 2 night, match 3 day ...
        AlwaysDay = 2,
        AlwaysNight = 3
    }

    public static class PowerInfo
    {
        public static bool IsCurse(PowerKind k)
        {
            return k == PowerKind.FreezeCurse || k == PowerKind.WildArrowCurse || k == PowerKind.ReverseCurse;
        }

        public static string Title(PowerKind k)
        {
            switch (k)
            {
                case PowerKind.CarBuster: return "CAR BUSTER";
                case PowerKind.Shield: return "SHIELD";
                case PowerKind.SpreadShot: return "SHOTGUN PURSE";
                case PowerKind.SpeedBoost: return "TURBO HOPS";
                case PowerKind.Magnet: return "MAGNET";
                case PowerKind.SlowMo: return "SLOW-MO";
                case PowerKind.FreezeCurse: return "FREEZE!";
                case PowerKind.WildArrowCurse: return "WILD ARROW!";
                case PowerKind.ReverseCurse: return "BACKWARDS!";
                default: return k.ToString();
            }
        }

        public static string Hint(PowerKind k)
        {
            switch (k)
            {
                case PowerKind.CarBuster: return "Your throws blow up cars";
                case PowerKind.Shield: return "Blocks car and purse hits";
                case PowerKind.SpreadShot: return "Throws fly in a fan";
                case PowerKind.SpeedBoost: return "Longer hops";
                case PowerKind.Magnet: return "Pulls pickups to you";
                case PowerKind.SlowMo: return "The whole world slows down";
                case PowerKind.FreezeCurse: return "Rival frozen in place";
                case PowerKind.WildArrowCurse: return "Rival's arrow goes wild";
                case PowerKind.ReverseCurse: return "Rival's controls flipped";
                default: return "";
            }
        }

        public static string EventTitle(ChaosEventKind k)
        {
            switch (k)
            {
                case ChaosEventKind.Blackout: return "BLACKOUT!";
                case ChaosEventKind.Fog: return "PEA SOUP FOG!";
                case ChaosEventKind.WrongWay: return "WRONG WAY!";
                case ChaosEventKind.MonsterTrucks: return "MONSTER TRUCKS!";
                case ChaosEventKind.PickupRain: return "PURSE RAIN!";
                case ChaosEventKind.HonkHour: return "HONK HOUR!";
                case ChaosEventKind.DiscoNight: return "DISCO NIGHT!";
                default: return k.ToString();
            }
        }

        public static string EventSubtitle(ChaosEventKind k)
        {
            switch (k)
            {
                case ChaosEventKind.Blackout: return "Lights out. Watch the headlights";
                case ChaosEventKind.Fog: return "Can't see a thing";
                case ChaosEventKind.WrongWay: return "Some lanes turn around";
                case ChaosEventKind.MonsterTrucks: return "Cars just got bigger";
                case ChaosEventKind.PickupRain: return "Free stuff, everywhere";
                case ChaosEventKind.HonkHour: return "Everybody is late for bingo";
                case ChaosEventKind.DiscoNight: return "Dodge to the beat";
                default: return "";
            }
        }
    }
}
