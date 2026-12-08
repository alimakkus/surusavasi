using System;
using SuruSavasi.Core;

namespace SuruSavasi.Services
{
    public class LocalSaveService : ISaveService
    {
        public SaveData Data { get; private set; } = new SaveData();
        public void Load(Action<SaveData> done) { Data = SaveSystem.Load(); done?.Invoke(Data); }
        /// <summary>Hesap silindikten sonra true: kapanırken eski kayıt yeniden yazılmasın.</summary>
        public static bool Frozen;
        public void Save() { if (!Frozen) SaveSystem.Save(Data); }
    }
}
