using System;
using Engine;

namespace Game {
    /// <summary>
    /// Gerador de terreno 2.4 com rios realistas (Etapa 1).
    /// Herda do gerador original e sobrescreve só o CalculateHeight.
    /// </summary>
    public class RealisticTerrainGenerator : TerrainContentsGenerator24 {
        public RealisticTerrainGenerator(SubsystemTerrain subsystemTerrain) : base(subsystemTerrain) { }

        // Transição suave (0 -> 1) sem quinas
        public static float RiverSmooth(float t) => t * t * (3f - 2f * t);

        public override float CalculateHeight(float x, float z) {
            float num = TGOceanSlope
                + TGOceanSlopeVariation
                * MathUtils.PowSign(2f * SimplexNoise.OctavedNoise(x + m_mountainsOffset.X, z + m_mountainsOffset.Y, 0.01f, 1, 2f, 0.5f) - 1f, 0.5f);
            float num2 = CalculateOceanShoreDistance(x, z);
            float num3 = MathUtils.Saturate(2f - 0.05f * MathF.Abs(num2));
            float num4 = MathUtils.Saturate(MathF.Sin(TGIslandsFrequency * num2));
            float num5 = MathUtils.Saturate(MathUtils.Saturate((0f - num) * num2) - 0.85f * num4);
            float num6 = MathUtils.Saturate(MathUtils.Saturate(0.05f * (0f - num2 - 10f)) - num4);
            float v = CalculateMountainRangeFactor(x, z);
            float f = (1f - num3) * SimplexNoise.OctavedNoise(x, z, 0.001f / TGBiomeScaling, 2, 2f, 0.5f);
            float f2 = (1f - num3) * SimplexNoise.OctavedNoise(x, z, 0.0017f / TGBiomeScaling, 2, 4f, 0.7f);
            float num7 = (1f - num6) * (1f - num3) * Squish(v, 1f - TGHillsPercentage, 1f - TGMountainsPercentage);
            float num8 = (1f - num6) * Squish(v, 1f - TGMountainsPercentage, 1f);
            float num9 = 1f * SimplexNoise.OctavedNoise(x, z, TGHillsFrequency, TGHillsOctaves, 1.93f, TGHillsPersistence);
            float amplitudeStep = MathUtils.Lerp(0.75f * TGMountainsDetailPersistence, 1.33f * TGMountainsDetailPersistence, f);
            float num10 = 1.5f * SimplexNoise.OctavedNoise(x, z, TGMountainsDetailFreq, TGMountainsDetailOctaves, 1.98f, amplitudeStep) - 0.5f;
            float num13 = -50f * num5 + TGHeightBias;
            float num14 = MathUtils.Lerp(0f, 8f, f);
            float num15 = MathUtils.Lerp(0f, -6f, f2);
            float num16 = TGHillsStrength * num7 * num9;
            float num17 = TGMountainsStrength * num8 * num10;

            // Altura do terreno SEM rios (igual ao original)
            float num18 = num13 + num14 + num15 + num17 + num16;

            // ---------------- RIOS V2 ----------------

            // 1) Domain warping: entorta o traçado (meandros)
            float warpX = 140f * (2f * SimplexNoise.OctavedNoise(x + m_riversOffset.X + 7000f, z + m_riversOffset.Y, 0.004f, 2, 2f, 0.5f) - 1f);
            float warpZ = 140f * (2f * SimplexNoise.OctavedNoise(x + m_riversOffset.X, z + m_riversOffset.Y + 7000f, 0.004f, 2, 2f, 0.5f) - 1f);

            // 2) Distância até o centro do rio (0 = meio do rio)
            float riverDist = MathF.Abs(
                2f * SimplexNoise.OctavedNoise(x + warpX + m_riversOffset.X, z + warpZ + m_riversOffset.Y, 0.001f, 4, 2f, 0.5f) - 1f
            );

            // 3) Largura variável
            float widthNoise = SimplexNoise.OctavedNoise(x + m_riversOffset.X - 5000f, z + m_riversOffset.Y - 5000f, 0.0008f, 2, 2f, 0.5f);
            float estuary = MathUtils.Saturate(1f - num2 / 500f);        // 1 perto do mar
            float halfWidth = MathUtils.Lerp(0.010f, 0.026f, widthNoise)
                * (1f + 1.5f * estuary)                                   // foz mais larga
                * MathUtils.Lerp(1f, 0.6f, num8);                         // mais estreito nas montanhas

            // 4) Perfis suaves
            float channel = 1f - RiverSmooth(MathUtils.Saturate(riverDist / halfWidth));
            float floodplain = 1f - RiverSmooth(MathUtils.Saturate(riverDist / (halfWidth * 3.5f)));

            // 5) Leito: rios largos são mais fundos
            float depthT = MathUtils.Saturate((halfWidth - 0.010f) / 0.030f);
            float bedHeight = MathUtils.Lerp(-3f, -9f, depthT);

            // 6) Margens só em terreno baixo; em terreno alto vira desfiladeiro
            float lowland = 1f - MathUtils.Saturate((num18 - 2f) / 20f);
            float banks = MathUtils.Min(MathUtils.Lerp(num18, 1.5f, floodplain * 0.85f * lowland), num18);

            // 7) Escava o canal
            float num19 = MathUtils.Min(MathUtils.Lerp(banks, bedHeight, TGRiversStrength * channel), banks);

            // -------------- FIM RIOS V2 --------------

            return Math.Clamp(64f + num19, 10f, 251f);
        }
    }
}
