using System;
using System.Collections.Generic;

namespace ThermodynamicsSolarHeatingAddon.scripts
{
    /// <summary>
    /// Material properties for the new universal solar-heating formula.
    /// 
    /// Single wall:  E = s * cos(a) * f * (Tm + C * A)
    /// Double wall:  E = s * cos(a) * f * (Tm_out * (Tm_in + A_in * C_in) + A_out * Min(C_out, C_in / k))
    /// 
    /// Where:
    ///   s = face area (4 m²), a = sun angle (radians), f = solar flux (W/m²)
    ///   Tm = transmissivity (τ), C = conductivity (λ), A = absorptivity (α)
    ///   k = conductor length penalty = 1.2
    ///   _out = outer layer (sun side), _in = inner layer (room side)
    /// </summary>
    public static class ThermalConstants
    {
        public enum Material
        {
            Default,
            Iron,
            Steel,
            Composite,
            Insulation,
            Glass,
            ForceField,
            // Fixed properties for structures that are NOT fully built yet — used
            // regardless of the prefab's real material until the build completes.
            Unfinished
        }

        // Material properties: (transmissivity Tm, conductivity C, absorptivity A)
        private static readonly Dictionary<Material, (float Tm, float C, float A)> materialProps =
            new Dictionary<Material, (float, float, float)>
        {
            {Material.Default,     (0f,    1f,    0.3f)},
            {Material.Iron,        (0f,    1f,    0.3f)},
            {Material.Steel,       (0f,    0.8f,  0.15f)},
            {Material.Composite,   (0f,    0.4f,  0.25f)},
            {Material.Insulation,  (0f,    0.05f, 0.5f)},
            {Material.Glass,       (0.85f, 0.15f, 0.05f)},
            {Material.ForceField,  (0.01f, 0.001f, 0.001f)},
            // Not-fully-built placeholder: fixed Tm/C/A for any unfinished wall/door/window
            // (user spec); the reversed-wall rule does not apply to it — orientation is irrelevant.
            {Material.Unfinished,  (0.7f,  1f,    0.5f)},
        };

        // Prefab -> material mapping (unchanged)
        private static readonly Dictionary<string, Material> prefabToMaterial =
            new Dictionary<string, Material>
        {
            // Frames
            {"StructureFrameIron", Material.Iron},
            {"StructureFrame", Material.Steel},

            // Composite walls
            {"StructureCompositeWall", Material.Composite},
            {"StructureCompositeWall02", Material.Composite},
            {"StructureCompositeWall03", Material.Composite},
            {"StructureCompositeWall04", Material.Composite},
            {"StructureCompositeWindow", Material.Glass},

            // Window shutters
            {"StructureCompositeWindowShutter", Material.Glass},
            {"StructureCompositeWindowShutterConnector", Material.Composite},
            {"StructureCompositeWindowShutterController", Material.Composite},

            // Arch walls
            {"StructureWallArch", Material.Steel},
            {"StructureWallArchArrow", Material.Steel},
            {"StructureWallArchPlating", Material.Steel},
            {"StructureWallArchTwoTone", Material.Steel},

            // Flat walls
            {"StructureWallFlat", Material.Steel},
            {"StructureWallLargePanel", Material.Steel},
            {"StructureWallLargePanelArrow", Material.Steel},
            {"StructureWallPlating", Material.Steel},
            {"StructureWallSmallPanelsAndHatch", Material.Steel},
            {"StructureWallSmallPanelsArrow", Material.Steel},
            {"StructureWallSmallPanelsMonoChrome", Material.Steel},
            {"StructureWallSmallPanelsTwoTone", Material.Steel},
            {"StructureWallSmallPanelsOpen", Material.Steel},

            // Geometry walls
            {"StructureWallGeometryStreight", Material.Steel},
            {"StructureWallGeometryCorner", Material.Steel},
            {"StructureWallGeometryTMirrored", Material.Steel},
            {"StructureWallGeometryT", Material.Steel},

            // Iron walls
            {"StructureWallIron", Material.Iron},
            {"StructureWallIron02", Material.Iron},
            {"StructureWallIron03", Material.Iron},
            {"StructureWallIron04", Material.Iron},
            {"StructureCompositeWindowIron", Material.Glass},

            // Padded walls (insulation)
            {"StructureWallPadding", Material.Insulation},
            {"StructureWallPaddedArch", Material.Insulation},
            {"StructureWallPaddingLightFitting", Material.Insulation},
            {"StructureWallPaddedArchLightsFittings", Material.Insulation},
            {"StructureWallPaddedArchLightFittingTop", Material.Insulation},
            {"StructureWallPaddingArchVent", Material.Insulation},
            {"StructureWallPaddedNoBorder", Material.Insulation},
            {"StructureWallPaddingThin", Material.Insulation},
            {"StructureWallPaddedThinNoBorder", Material.Insulation},
            {"StructureWallPaddedWindow", Material.Glass},
            {"StructureWallPaddedWindowThin", Material.Glass},

            // Reinforced walls
            {"StructureReinforcedWall", Material.Steel},
            {"StructureReinforcedCompositeWindowSteel", Material.Glass},
            {"StructureReinforcedCompositeWindow", Material.Glass},
            {"StructureReinforcedWallPaddedWindow", Material.Glass},
            {"StructureReinforcedWallPaddedWindowThin", Material.Glass},

            // Doors
            {"StructureBlastDoor", Material.Steel},
            {"StructureGlassDoor", Material.Glass},
            {"StructureCompositeDoor", Material.Composite},
            {"StructureManualHatch", Material.Iron},
            {"StructureInteriorDoorGlass", Material.Glass},
            {"StructureInteriorDoorPadded", Material.Insulation},
            {"StructureInteriorDoorPaddedThin", Material.Insulation},
            {"StructureInteriorDoorTriangle", Material.Composite},
            {"StructureRobotArmDoor", Material.Steel},

            // Force field
            {"StructureForceFieldDoor", Material.ForceField},
            {"StructureForceFieldDoor2x1", Material.ForceField},
            {"StructureForceFieldDoor4x2", Material.ForceField},
        };

        // Conductor length penalty for double walls
        public const float ConductorLengthPenalty = 1.2f;

        // Walls placed "backwards" (inner face pointing away from the room, i.e. the
        // panel's face normal Structure.Forward points away from the room side) absorb
        // this fraction of the incident sunlight regardless of material — except glass
        // and force fields, which keep their normal absorptivity.
        public const float ReversedWallAbsorptivity = 0.85f;

        // Sun-facing face area of one wall panel, in m².
        // A grid cell is 2x2 (world units == meters), so ONE exposed face is
        // 2 m * 2 m = 4 m².
        public const float FaceArea = 4f;

        public static Material GetMaterial(string prefabName)
        {
            if (prefabName != null && prefabToMaterial.TryGetValue(prefabName, out var m))
                return m;
            return Material.Default;
        }

        public static bool IsSolarPanel(string prefabName)
        {
            return prefabName != null && prefabToMaterial.ContainsKey(prefabName);
        }

        /// <summary>
        /// Materials exempt from the reversed-wall absorptivity override:
        /// glass (greenhouse model, Tm-driven), force fields (sealed, near-transparent)
        /// and unfinished structures (fixed properties — orientation is irrelevant
        /// until the build completes).
        /// </summary>
        public static bool IsReversedAbsorptivityExempt(Material m)
        {
            return m == Material.Glass || m == Material.ForceField || m == Material.Unfinished;
        }

        /// <summary>
                        /// Get material properties: (transmissivity Tm, conductivity C, absorptivity A)
                        /// </summary>
                        public static (float Tm, float C, float A) GetProps(Material m)
                        {
                            var (Tm, C, A) = materialProps.TryGetValue(m, out var v) ? v : (0f, 1f, 0f);
                            if (m == Material.Glass)
                            {
                                // Apply glass transmissivity multiplier from config (default 1.0 = vanilla Tm=0.85)
                                float glassMult = ConfigManager.Entry_GlassTransmissionMultiplier != null 
                                    ? ConfigManager.Entry_GlassTransmissionMultiplier.Value 
                                    : 1.0f;
                                Tm = 0.85f * glassMult;
                            }
                            return (Tm, C, A);
                        }

        /// <summary>
        /// Get material properties with an absorptivity override.
        /// aOverride >= 0 replaces the material's A (reversed-wall rule); negative = default A.
        /// </summary>
        public static (float Tm, float C, float A) GetProps(Material m, float aOverride)
        {
            var (Tm, C, A) = GetProps(m);
            if (aOverride >= 0f) A = aOverride;
            return (Tm, C, A);
        }

        /// <summary>
        /// Compute solar heating factor for a single layer.
        /// Formula: Tm + C * A
        /// </summary>
        public static float SingleWallFactor(Material m)
        {
            var (Tm, C, A) = GetProps(m);
            return Tm + C * A;
        }

        /// <summary>
        /// Compute solar heating factor for a double wall (outer + inner).
        /// Formula: Tm_out * (Tm_in + A_in * C_in) + A_out * Min(C_out, C_in / k)
        /// </summary>
        public static float DoubleWallFactor(Material outer, Material inner)
        {
            var (Tm_out, C_out, A_out) = GetProps(outer);
            var (Tm_in,  C_in,  A_in)  = GetProps(inner);
            float k = ConductorLengthPenalty;
            return Tm_out * (Tm_in + A_in * C_in) + A_out * Math.Min(C_out, C_in / k);
        }

        /// <summary>
        /// Compute solar heating factor for a triple wall (outer + mid + inner).
        /// Extends the double-wall formula recursively.
        /// </summary>
        public static float TripleWallFactor(Material outer, Material mid, Material inner)
        {
            // Treat (outer+mid) as combined outer for inner layer
            var (Tm_om, C_om, A_om) = CombineTwoLayers(outer, mid);
            var (Tm_in, C_in, A_in) = GetProps(inner);
            float k = ConductorLengthPenalty;
            return Tm_om * (Tm_in + A_in * C_in) + A_om * Math.Min(C_om, C_in / k);
        }

        /// <summary>
        /// Combine two layers into equivalent single layer for recursive formula.
        /// </summary>
        private static (float Tm, float C, float A) CombineTwoLayers(Material outer, Material inner)
        {
            var (Tm_out, C_out, A_out) = GetProps(outer);
            var (Tm_in,  C_in,  A_in)  = GetProps(inner);
            float k = ConductorLengthPenalty;
            
            // Equivalent properties of the combined layer (using the new formula)
            float Tm_comb = Tm_out * (Tm_in + A_in * C_in) + A_out * Math.Min(C_out, C_in / k);
            float C_comb = Math.Min(C_out, C_in); // bottleneck conductivity
            float A_comb = A_out + Tm_out * A_in;  // absorptivity cascades through transmissivity
            return (Tm_comb, C_comb, A_comb);
        }

        /// <summary>
        /// Generic N-layer factor computation.
        /// </summary>
        public static float MultiLayerFactor(params Material[] layers)
        {
            if (layers.Length == 0) return 0f;
            if (layers.Length == 1) return SingleWallFactor(layers[0]);
            if (layers.Length == 2) return DoubleWallFactor(layers[0], layers[1]);
            if (layers.Length == 3) return TripleWallFactor(layers[0], layers[1], layers[2]);
            
            // For 4+ layers, fold from outside in
            var (Tm_acc, C_acc, A_acc) = GetProps(layers[0]);
            for (int i = 1; i < layers.Length; i++)
            {
                var (Tm_in, C_in, A_in) = GetProps(layers[i]);
                float k = ConductorLengthPenalty;
                // New formula: Tm_out * (Tm_in + A_in * C_in) + A_out * Min(C_out, C_in / k)
                float Tm_new = Tm_acc * (Tm_in + A_in * C_in) + A_acc * Math.Min(C_acc, C_in / k);
                float C_new = Math.Min(C_acc, C_in);
                float A_new = A_acc + Tm_acc * A_in;
                (Tm_acc, C_acc, A_acc) = (Tm_new, C_new, A_new);
            }
            return Tm_acc; // Final equivalent factor
        }

        /// <summary>
        /// Generic N-layer factor computation with per-layer absorptivity overrides.
        /// aOverrides[i] >= 0 replaces layer i's absorptivity (reversed-wall rule:
        /// 0.85 for backwards-placed walls); a null array or negative entries keep the
        /// material default. Algebraically identical to MultiLayerFactor(layers) when
        /// no overrides are present (same fold as the 1/2/3/N-layer cases above).
        /// </summary>
        public static float MultiLayerFactor(Material[] layers, float[] aOverrides)
        {
            if (layers == null || layers.Length == 0) return 0f;
            if (layers.Length == 1)
            {
                var (Tm1, C1, A1) = GetProps(layers[0], aOverrides != null ? aOverrides[0] : -1f);
                return Tm1 + C1 * A1;
            }

            float k = ConductorLengthPenalty;
            var (Tm_acc, C_acc, A_acc) = GetProps(layers[0], aOverrides != null ? aOverrides[0] : -1f);
            for (int i = 1; i < layers.Length; i++)
            {
                var (Tm_in, C_in, A_in) = GetProps(layers[i], aOverrides != null ? aOverrides[i] : -1f);
                // New formula: Tm_out * (Tm_in + A_in * C_in) + A_out * Min(C_out, C_in / k)
                float Tm_new = Tm_acc * (Tm_in + A_in * C_in) + A_acc * Math.Min(C_acc, C_in / k);
                float C_new = Math.Min(C_acc, C_in);
                float A_new = A_acc + Tm_acc * A_in;
                (Tm_acc, C_acc, A_acc) = (Tm_new, C_new, A_new);
            }
            return Tm_acc; // Final equivalent factor
        }
    }
}
