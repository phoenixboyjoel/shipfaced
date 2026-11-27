namespace Shipfaced.Sim
{
    public static class SalvageRules
    {
        public const float SpawnAheadM = 30f, RemoveAsternM = 40f;
        public const float FirstAfterS = 15f, QuietBeforeEndS = 15f, GapMinS = 20f, GapMaxS = 30f;
        public const float NearMinM = 0.5f, NearMaxM = 1.5f, FarMinM = 4f, FarMaxM = 12f;
        public const float HandYesM = 1.5f, HandNoM = 2.5f;
        public const float CrateSizeM = 0.6f, CrateMassKg = 12f;
        // TODO(joel): the bonus per crate is yours to set. 40 is a stand-in against the fee of 500.
        public const int CrateBonus = 40;
    }
}
