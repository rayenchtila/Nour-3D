namespace OceanDiscovery.Pollution
{
    /// <summary>Recycling / disposal streams used by the sorting station.</summary>
    public enum BinCategory
    {
        Plastic = 0,
        Metal = 1,
        Glass = 2,
        Hazardous = 3,
        GearRubber = 4,
    }

    public enum ToolId
    {
        Grabber = 0,
        Cutter = 1,
        Sealant = 2,
        Skimmer = 3,
    }

    public enum FocusKind
    {
        None,
        Waste,
        Leak,
        NetStrand,
        Animal,
        Bin,
        Oil,
    }

    public enum GameState
    {
        Boot,
        Briefing,
        Diving,
        Paused,
        Quiz,
        Results,
    }

    public enum HazardLevel
    {
        Low,
        Moderate,
        High,
    }

    public enum ToastKind
    {
        Info,
        Success,
        Warning,
        Error,
        Learn,
    }

    public enum ObjectiveType
    {
        ScanItems,
        SortItems,
        SealLeaks,
        RemoveOil,
        CutNetStrands,
        FreeAnimals,
        OceanHealth,
        CompleteQuiz,
    }

    public static class BinCategoryExtensions
    {
        public static string Label(this BinCategory c)
        {
            switch (c)
            {
                case BinCategory.Plastic: return "Plastic";
                case BinCategory.Metal: return "Metal";
                case BinCategory.Glass: return "Glass";
                case BinCategory.Hazardous: return "Hazardous";
                case BinCategory.GearRubber: return "Gear & Rubber";
                default: return c.ToString();
            }
        }

        public static string Description(this BinCategory c)
        {
            switch (c)
            {
                case BinCategory.Plastic: return "Bottles, bags, packaging, containers and foam.";
                case BinCategory.Metal: return "Cans, tins, drums and scrap metal.";
                case BinCategory.Glass: return "Bottles and jars.";
                case BinCategory.Hazardous: return "Chemicals, fuel, batteries and anything that leaks toxins.";
                case BinCategory.GearRubber: return "Nets, lines, ropes and tyres.";
                default: return string.Empty;
            }
        }

        public static string Hex(this BinCategory c)
        {
            switch (c)
            {
                case BinCategory.Plastic: return "#3D8BFF";
                case BinCategory.Metal: return "#9FB3BF";
                case BinCategory.Glass: return "#3FC380";
                case BinCategory.Hazardous: return "#E5604D";
                case BinCategory.GearRubber: return "#F2B24C";
                default: return "#FFFFFF";
            }
        }
    }
}
