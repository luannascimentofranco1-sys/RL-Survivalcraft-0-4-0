using Engine;
using GameEntitySystem;

namespace Game {
    public class RealisticTerrainModLoader : ModLoader {
        public override void __ModInitialize() {
            // Pede ao jogo para chamar OnProjectLoaded neste loader
            ModsManager.RegisterHook("OnProjectLoaded", this);
        }

        public override void OnProjectLoaded(Project project) {
            SubsystemTerrain subsystemTerrain = project.FindSubsystem<SubsystemTerrain>(false);
            if (subsystemTerrain == null) {
                return;
            }
            // Só troca se for o gerador padrão 2.4 (ignora mundos planos, versões antigas e outros mods)
            if (subsystemTerrain.TerrainContentsGenerator != null
                && subsystemTerrain.TerrainContentsGenerator.GetType() == typeof(TerrainContentsGenerator24)) {
                subsystemTerrain.TerrainContentsGenerator = new RealisticTerrainGenerator(subsystemTerrain);
                Log.Information("RealisticTerrain: gerador de terreno substituído.");
            }
        }
    }
}
