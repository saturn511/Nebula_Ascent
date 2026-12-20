using System;
using UnityEngine;

namespace SpaceAdventure
{
    /// <summary>
    /// Single entry point for saving and loading. The whole SaveData object is stored as JSON
    /// under one PlayerPrefs key.
    /// </summary>
    public static class SaveSystem
    {
        public const string SaveKey = "nebula_save_v1";

        public static SaveData Current { get; private set; }
        public static event Action OnSaveChanged;

        public static SaveData Load()
        {
            if (PlayerPrefs.HasKey(SaveKey))
            {
                try
                {
                    Current = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                }
                catch (Exception)
                {
                    Current = null;
                }
            }
            if (Current == null) Current = new SaveData();
            Current.Sanitize();
            return Current;
        }

        public static SaveData EnsureLoaded()
        {
            if (Current == null) Load();
            return Current;
        }

        public static void Save()
        {
            EnsureLoaded();
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Current));
            PlayerPrefs.Save();
            if (OnSaveChanged != null) OnSaveChanged();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            Current = new SaveData();
            Current.Sanitize();
            Save();
        }
    }
}
