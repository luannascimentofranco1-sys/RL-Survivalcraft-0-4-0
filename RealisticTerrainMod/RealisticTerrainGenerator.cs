using System;
using Engine;

namespace Game {
    /// <summary>
    /// Gerador de terreno 2.4 com rios realistas (Etapa 1).
    /// Herda do gerador original e sobrescreve só o CalculateHeight.
    /// </summary>
    public class RealisticTerrainGenerator : TerrainContentsGenerator24 {
        public RealisticTerrainGenerator(SubsystemTerrain subsystemTerrain) : base(subsystemTerrain) {
            // Etapa 2: pedras no fundo e nas margens. Ordem 450 = logo depois do GenerateSurface (400)
            // e antes da grama (passo 4), então onde virar pedra a grama não nasce.
            ChunkGenerationStep3.Add(new ChunkGenerationStep(450, GenerateRiverStones));
            ChunkGenerationStep3.Sort((a, b) => a.GenerateOrder.CompareTo(b.GenerateOrder));

            // Relevo: a "turbulência" desloca o terreno em 3D e é o que cria buracos, arcos e
            // pedaços flutuantes nas montanhas. Reduzida (original: força 55, frequência 0,03).
            TGTurbulenceStrength = 16f;
            TGTurbulenceFreq = 0.02f;
        }

        // Transição suave (0 -> 1) sem quinas
        public static float RiverSmooth(float t) => t * t * (3f - 2f * t);

        // Ruído de cristas: cada oitava vira uma "crista" (1 - |2n-1|, elevada ao quadrado) e
        // a oitava seguinte só aparece onde a anterior já era alta. Resultado: cristas nítidas
        // ligadas por vales, em vez de morros arredondados. Retorna ~0..1.
        public static float RidgedMultifractal(float x, float z, float frequency, int octaves, float lacunarity, float gain) {
            float sum = 0f;
            float norm = 0f;
            float amp = 1f;
            float weight = 1f;
            for (int i = 0; i < octaves; i++) {
                float n = 1f - MathF.Abs(2f * SimplexNoise.Noise(x * frequency, z * frequency) - 1f);
                n = n * n * weight;
                weight = MathUtils.Saturate(n * 2f);
                sum += n * amp;
                norm += amp;
                frequency *= lacunarity;
                amp *= gain;
            }
            return sum / norm;
        }

        // Quantos blocos cada rio ganha em cada margem (2 = 4 blocos a mais de largura total)
        public float RiverExtraBlocks = 2f;

        // Valor "assinado" do rio: 0 no centro, + de um lado e - do outro. Suave (sem quina),
        // com meandros (domain warping). O módulo dele é a distância usada nos rios.
        protected virtual float SignedRiver(float x, float z) {
            float warpX = 140f * (2f * SimplexNoise.OctavedNoise(x + m_riversOffset.X + 7000f, z + m_riversOffset.Y, 0.004f, 2, 2f, 0.5f) - 1f);
            float warpZ = 140f * (2f * SimplexNoise.OctavedNoise(x + m_riversOffset.X, z + m_riversOffset.Y + 7000f, 0.004f, 2, 2f, 0.5f) - 1f);
            return 2f * SimplexNoise.OctavedNoise(x + warpX + m_riversOffset.X, z + warpZ + m_riversOffset.Y, 0.001f, 4, 2f, 0.5f) - 1f;
        }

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

            // ---------------- RELEVO V1 ----------------
            // Colinas: antes era 1 oitava de ruído (bolhas todas iguais). Agora: 4 oitavas
            // sobre um domínio levemente entortado, com um toque de cristas suaves.
            float hwx = 40f * (2f * SimplexNoise.OctavedNoise(x + 300f, z, 0.006f, 2, 2f, 0.5f) - 1f);
            float hwz = 40f * (2f * SimplexNoise.OctavedNoise(x, z + 300f, 0.006f, 2, 2f, 0.5f) - 1f);
            float hillBase = SimplexNoise.OctavedNoise(x + hwx, z + hwz, 0.009f, 4, 2f, 0.45f);
            float hillRidge = 1f - MathF.Abs(2f * SimplexNoise.OctavedNoise(x + hwx, z + hwz, 0.006f, 3, 2.1f, 0.5f) - 1f);
            float num9 = MathUtils.Saturate(0.5f + 1.6f * (hillBase - 0.5f) + 0.35f * (hillRidge - 0.77f));

            // Montanhas: massa de base + cristas e vales (ridged multifractal), com o domínio
            // entortado. Antes era um ruído liso, que dava montanhas em "blocos arredondados".
            float mwx = 60f * (2f * SimplexNoise.OctavedNoise(x + 900f, z, 0.003f, 2, 2f, 0.5f) - 1f);
            float mwz = 60f * (2f * SimplexNoise.OctavedNoise(x, z + 900f, 0.003f, 2, 2f, 0.5f) - 1f);
            float massif = SimplexNoise.OctavedNoise(x + mwx, z + mwz, 0.0022f, 3, 2f, 0.55f);
            float num10 = MathUtils.Saturate(0.45f * massif + 0.80f * RidgedMultifractal(x + mwx, z + mwz, 0.003f, 3, 2.05f, 0.40f) - 0.22f);

            // Micro-relevo: planícies deixam de ser régua (só no interior, longe do mar e das montanhas)
            float inland = MathUtils.Saturate((num2 - 20f) / 60f);
            float micro = (2f * SimplexNoise.OctavedNoise(x, z, 0.03f, 2, 2.1f, 0.5f) - 1f) * 1.2f * (1f - 0.7f * num8) * inland;
            // -------------- FIM RELEVO V1 --------------
            float num13 = -50f * num5 + TGHeightBias;
            float num14 = MathUtils.Lerp(0f, 8f, f);
            float num15 = MathUtils.Lerp(0f, -6f, f2);
            float num16 = TGHillsStrength * num7 * num9;
            float num17 = TGMountainsStrength * num8 * num10;

            // Altura do terreno SEM rios (igual ao original)
            float num18 = num13 + num14 + num15 + num17 + num16 + micro;

            // ---------------- RIOS V3 ----------------

            // 1) Posição em relação ao centro do rio: 0 = centro; sinal = lado da margem.
            //    O traçado (meandros) é o mesmo da versão anterior.
            float signedRiver = SignedRiver(x, z);
            float riverDist = MathF.Abs(signedRiver);

            float channel = 0f;
            float floodplain = 0f;
            float bedHeight = 0f;

            // Longe de qualquer rio (> 0,36) nada disso importa: pula o custo extra
            if (riverDist < 0.36f) {
                // 2) Gradiente local: quantas unidades do ruído valem 1 bloco AQUI.
                //    (Medi: varia ~16x ao longo do rio, por isso uma distância fixa em unidades
                //    do ruído dava rios de 1 a 20 blocos. Convertendo para blocos fica uniforme.)
                float gx = (SignedRiver(x + 3f, z) - signedRiver) / 3f;
                float gz = (SignedRiver(x, z + 3f) - signedRiver) / 3f;
                float perBlock = MathUtils.Max(MathF.Sqrt(gx * gx + gz * gz), 0.0004f);

                // 3) Alarga o rio em RiverExtraBlocks blocos de cada lado
                float d = MathUtils.Max(0f, riverDist - RiverExtraBlocks * perBlock);

                // 4) Largura variável
                float widthNoise = SimplexNoise.OctavedNoise(x + m_riversOffset.X - 5000f, z + m_riversOffset.Y - 5000f, 0.0008f, 2, 2f, 0.5f);
                float estuary = MathUtils.Saturate(1f - num2 / 500f);        // 1 perto do mar
                float halfWidth = MathUtils.Lerp(0.010f, 0.026f, widthNoise)
                    * (1f + 1.5f * estuary)                                   // foz mais larga
                    * MathUtils.Lerp(1f, 0.6f, num8);                         // mais estreito nas montanhas

                // 5) Perfis suaves: canal (água) e várzea (margens)
                channel = 1f - RiverSmooth(MathUtils.Saturate(d / halfWidth));
                floodplain = 1f - RiverSmooth(MathUtils.Saturate(d / (halfWidth * 3.5f)));

                // 6) Leito: rios largos são mais fundos (-3 a -9 blocos do nível do mar)
                float depthT = MathUtils.Saturate((halfWidth - 0.010f) / 0.030f);
                bedHeight = MathUtils.Lerp(-3f, -9f, depthT);
            }

            // 7) Margens só em terreno baixo; em terreno alto vira desfiladeiro
            float lowland = 1f - MathUtils.Saturate((num18 - 2f) / 20f);
            float banks = MathUtils.Min(MathUtils.Lerp(num18, 1.5f, floodplain * 0.85f * lowland), num18);

            // 8) Escava o canal
            float num19 = MathUtils.Min(MathUtils.Lerp(banks, bedHeight, TGRiversStrength * channel), banks);

            // -------------- FIM RIOS V3 --------------

            return Math.Clamp(64f + num19, 10f, 251f);
        }

        // ---------------- ETAPA 2: PEDRAS EM RIOS E LAGOS ----------------
        // Fundo (água doce): cascalho misturado com calcário.
        // Margens (1 a 3 blocos acima da água): cascalho mais frequente rente à água,
        // (também misturado com calcário). Só troca terra comum (nunca areia, argila ou praia).
        public virtual void GenerateRiverStones(TerrainChunk chunk) {
            int oceanLevel = OceanLevel;
            int scanStart = Math.Min(oceanLevel + 4, 254);
            int floor = Math.Max(oceanLevel - 30, 1);
            int gravel = GravelBlock.Index;
            int limestone = LimestoneBlock.Index;
            bool[,] waterGrid = null; // calculada só quando necessário (ver BuildWaterGrid)

            for (int i = 0; i < 16; i++) {
                for (int j = 0; j < 16; j++) {
                    // Terreno já sólido acima da faixa de interesse: coluna alta, ignora
                    int top = chunk.GetCellContentsFast(i, scanStart, j);
                    if (top != 0 && top != 18) {
                        continue;
                    }
                    // Desce atravessando ar e água até o primeiro bloco sólido
                    int y = scanStart;
                    int contents = top;
                    while (y > floor && (contents == 0 || contents == 18)) {
                        y--;
                        contents = chunk.GetCellContentsFast(i, y, j);
                    }
                    // Só mexe em terra comum (2); areia, argila, arenito etc. ficam como estão
                    if (contents != 2) {
                        continue;
                    }
                    bool submerged = y < oceanLevel && chunk.GetCellContentsFast(i, y + 1, j) == 18;
                    int height = y - oceanLevel;
                    if (!submerged && (height < 0 || height > 3)) {
                        continue;
                    }

                    int x = chunk.Origin.X + i;
                    int z = chunk.Origin.Y + j;

                    // Só água doce: longe da costa (praias do mar já têm areia própria)
                    if (CalculateOceanShoreDistance(x, z) < 15f) {
                        continue;
                    }

                    // Margem só vale perto de água de verdade (até ~3 blocos). Sem isso, qualquer
                    // planície rente ao nível do mar virava campo de cascalho.
                    if (!submerged) {
                        if (waterGrid == null) {
                            waterGrid = BuildWaterGrid(chunk.Origin.X, chunk.Origin.Y, oceanLevel);
                        }
                        int gi = (i + 3) / 2;
                        int gj = (j + 3) / 2;
                        bool nearWater = false;
                        for (int a = gi - 1; a <= gi + 1 && !nearWater; a++) {
                            for (int b = gj - 1; b <= gj + 1; b++) {
                                if (waterGrid[a, b]) {
                                    nearWater = true;
                                    break;
                                }
                            }
                        }
                        if (!nearWater) {
                            continue;
                        }
                    }

                    float n = SimplexNoise.OctavedNoise(x + m_riversOffset.X + 1000f, z + m_riversOffset.Y - 1000f, 0.06f, 2, 2f, 0.5f);
                    float lime = SimplexNoise.OctavedNoise(x + m_riversOffset.X - 2000f, z + m_riversOffset.Y + 2000f, 0.025f, 2, 2f, 0.5f);

                    // Mistura cascalho e calcário bloco a bloco. O sorteio depende só da posição (igual
                    // entre chunks, sem emendas) e a proporção de calcário varia suavemente pela
                    // região: de 15% a 50%.
                    float limeShare = MathUtils.Lerp(0.15f, 0.50f, lime);
                    float pick = SimplexNoise.Hash(unchecked((x * 73856093) ^ (z * 19349663) ^ m_seed));
                    int stone = pick < limeShare ? limestone : gravel;

                    if (submerged) {
                        int material = n > 0.40f ? stone : 2;
                        if (material != 2) {
                            chunk.SetCellValueFast(i, y, j, Terrain.MakeBlockValue(material));
                            // Em pontos mais "pedregosos" a camada de pedra tem 2 blocos
                            if (n > 0.60f && y > 1 && chunk.GetCellContentsFast(i, y - 1, j) == 2) {
                                chunk.SetCellValueFast(i, y - 1, j, Terrain.MakeBlockValue(material));
                            }
                        }
                    }
                    else {
                        // Margem: quanto mais rente à água, maior a chance de cascalho
                        float t = n + 0.2f * (1f - height / 3f);
                        int material = t > 0.60f ? stone : 2;
                        if (material != 2) {
                            chunk.SetCellValueFast(i, y, j, Terrain.MakeBlockValue(material));
                        }
                    }
                }
            }
        }

        // Grade 11x11 (passo 2) cobrindo o chunk com 2 blocos de folga em cada lado.
        // true = o terreno ali fica abaixo do nível do mar, ou seja, tem água.
        // Usa só a função de altura, então é igual entre chunks vizinhos (sem emendas).
        protected virtual bool[,] BuildWaterGrid(int originX, int originZ, int oceanLevel) {
            bool[,] grid = new bool[11, 11];
            for (int a = 0; a < 11; a++) {
                for (int b = 0; b < 11; b++) {
                    grid[a, b] = CalculateHeight(originX - 2 + 2 * a, originZ - 2 + 2 * b) < oceanLevel;
                }
            }
            return grid;
        }
    }
}