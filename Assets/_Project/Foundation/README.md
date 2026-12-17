# World Foundation Simulation

Open `WorldFoundation.unity` and press Play. Select a village to view; the return button returns to the village list. All ten villages simulate logically even when their visual scene is unloaded.

## Customization
- `WorldDefinition.asset`: Authoritative clock, calendar, climate, and weather probability distribution for each village; 0% disables that weather state.
- `Villages`: Ten scenes and village data. Modify terrain and obstacles in the respective scene.
- `Population/Profiles`: Shared cohort trait assets across all villages to test environmental impacts on identical personalities.
- `Population/SurvivalExperiment.asset`: Authoritative survival rules, village resources, regeneration, and dwell placements; contains 100 residents total.
- Character objects in Hierarchy: Profiles, Home positions, Water access, and Food access. The presentation layer strictly mirrors logical simulation state.

## Navigation and Obstacles
After modifying terrain, colliders, or access points, run `World Foundation > Bake Navigation and Placements` outside of Play Mode. Save scenes prior to baking. This command builds NavMesh and grid data for all ten villages and updates access anchors.
Movement uses deterministic A* paths, cell reservations, and swept crowd collision inside the simulation kernel. Non-navigable obstacles cancel route attempts with backoff cooldowns. Crowds yield and give way smoothly without teleportation.

## Time, Simulation, and Persistence
The base calculation step is a 1-second world time quantum. `SimulationLOD` dynamically batches distant background villages without skipping physiological ticks. The 100x button accelerates world time, movement, and survival metabolism together.
`SURVIVAL / COMPARE` displays trait comparisons across villages; `SYNC ALL` catches up background states, and `EXPORT CSV` outputs telemetry data.
Save data in `persistentDataPath` captures full crowd navigation, social journals, and survivor vitals. Incompatible schemas are rejected safely.

## Code Architecture
- `Kernel`: Authoritative clock, climate, physiological metabolism, crowd navigation, and social simulation with zero UnityEngine scene dependencies.
- `Runtime`: Scene management, presentation views, persistence, HUD, and 3D selection.
- `Editor`: Custom inspectors, telemetry panels, and reciprocal navigation baking tools.
- `Tests/Foundation`: `RunKernelTests.ps1` for comprehensive zero-allocation kernel test suites.
