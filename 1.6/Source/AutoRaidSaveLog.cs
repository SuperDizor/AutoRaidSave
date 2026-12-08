using Verse;

namespace AutoRaidSave
{
    public static class AutoRaidSaveLog
    {
        public static void Debug(string message)
        {
            if (AutoRaidSaveMod.Settings?.debugLogging == true)
            {
                Log.Message("[AutoRaidSave] " + message);
            }
        }

        public static void Error(string message)
        {
            Log.Error("[AutoRaidSave] " + message);
        }
    }
}
