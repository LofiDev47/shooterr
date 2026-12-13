using Shooter.Enemies;
using Shooter.Managers;
using Shooter.Player;
using Shooter.UI;
using Shooter.Upgrades;
using Shooter.Weapons;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Shooter.EditorTools
{
    /// <summary>
    /// Structural checks for the generated scene. Logic tests cover gameplay rules;
    /// this covers the wiring that only exists in the serialized scene.
    /// Run with -executeMethod Shooter.EditorTools.SceneValidator.Validate
    /// </summary>
    public static class SceneValidator
    {
        private static int checks;
        private static int failures;

        public static void Validate()
        {
            checks = 0;
            failures = 0;

            if (!System.IO.File.Exists(ShooterSceneBuilder.ScenePath))
            {
                Debug.LogError("[Validate] Arena scene is missing.");
                Exit(1);
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ShooterSceneBuilder.ScenePath, OpenSceneMode.Single);

            GameManager gameManager = Object.FindAnyObjectByType<GameManager>();
            WaveSpawner waveSpawner = Object.FindAnyObjectByType<WaveSpawner>();
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            PlayerHealth playerHealth = Object.FindAnyObjectByType<PlayerHealth>();
            Weapon weapon = Object.FindAnyObjectByType<Weapon>();
            HUDController hud = Object.FindAnyObjectByType<HUDController>();
            DamageFlash damageFlash = Object.FindAnyObjectByType<DamageFlash>();
            UpgradeManager upgradeManager = Object.FindAnyObjectByType<UpgradeManager>();
            Camera camera = Object.FindAnyObjectByType<Camera>();
            SettingsManager settingsManager = Object.FindAnyObjectByType<SettingsManager>();
            MenuController menuController = Object.FindAnyObjectByType<MenuController>();

            Check(scene.IsValid(), "arena scene opens");
            Check(gameManager != null, "scene contains a GameManager");
            Check(waveSpawner != null, "scene contains a WaveSpawner");
            Check(player != null, "scene contains a PlayerController");
            Check(playerHealth != null, "scene contains a PlayerHealth");
            Check(weapon != null, "scene contains a Weapon");
            Check(hud != null, "scene contains the HUD controller");
            Check(damageFlash != null, "scene contains the damage flash");
            Check(upgradeManager != null, "scene contains an UpgradeManager");
            Check(camera != null, "scene contains a camera");
            Check(settingsManager != null, "scene contains a SettingsManager");
            Check(menuController != null, "scene contains a MenuController");

            if (menuController != null)
            {
                Check(menuController.gameManager != null, "MenuController is wired to GameManager");
                Check(menuController.settings != null, "MenuController is wired to SettingsManager");
                Check(menuController.hud != null, "MenuController is wired to the HUD");
            }

            if (gameManager != null)
            {
                Check(gameManager.State == GameState.Menu, "game starts in the main menu");
            }

            if (upgradeManager != null)
            {
                Check(upgradeManager.player != null, "UpgradeManager is wired to the player controller");
                Check(upgradeManager.playerHealth != null, "UpgradeManager is wired to player health");
                Check(upgradeManager.hud != null, "UpgradeManager is wired to the HUD");
                Check(upgradeManager.choicePanel != null, "UpgradeManager has a choice panel");
                Check(!upgradeManager.choicePanel.activeSelf, "the augment choice panel starts hidden");

                bool cardsWired = upgradeManager.cardTitles != null && upgradeManager.cardDescriptions != null &&
                    upgradeManager.cardTitles.Length == 4 && upgradeManager.cardDescriptions.Length == 4;

                if (cardsWired)
                {
                    cardsWired = upgradeManager.cardTitles.All(card => card != null) &&
                        upgradeManager.cardDescriptions.All(card => card != null);
                }

                Check(cardsWired, "the four augment cards are wired with title and description texts");
                Check(upgradeManager.choiceHintText != null, "the augment choice hint text is wired");
                Check(upgradeManager.choiceHintText?.text.Contains("4") == true, "the augment hint includes the fourth key");

                bool visualsWired = upgradeManager.cardRoots != null && upgradeManager.cardRoots.Length == 4 &&
                    upgradeManager.cardBackgrounds != null && upgradeManager.cardBackgrounds.Length == 4 &&
                    upgradeManager.cardAccents != null && upgradeManager.cardAccents.Length == 4 &&
                    upgradeManager.cardBadges != null && upgradeManager.cardBadges.Length == 4 &&
                    upgradeManager.cardRarities != null && upgradeManager.cardRarities.Length == 4;

                if (visualsWired)
                {
                    visualsWired = upgradeManager.cardRoots.All(root => root != null) &&
                        upgradeManager.cardBackgrounds.All(part => part != null) &&
                        upgradeManager.cardAccents.All(part => part != null) &&
                        upgradeManager.cardBadges.All(part => part != null) &&
                        upgradeManager.cardRarities.All(part => part != null);
                }

                Check(visualsWired, "the four augment card visuals are wired (background, accent, badge, rarity)");
                Check(upgradeManager.cardRoots != null && upgradeManager.cardRoots.All(root => root == null || !root.activeSelf),
                    "the augment cards start hidden behind the choice panel");
            }

            if (gameManager != null)
            {
                Check(gameManager.playerHealth != null, "GameManager is wired to player health");
                Check(gameManager.playerController != null, "GameManager is wired to the player controller");
                Check(gameManager.waveSpawner != null, "GameManager is wired to the wave spawner");
            }

            if (waveSpawner != null)
            {
                Check(waveSpawner.enemyPrefab != null, "WaveSpawner has an enemy prefab");
                Check(waveSpawner.playerTarget != null, "WaveSpawner has a player target");
                Check(waveSpawner.spawnPoints != null && waveSpawner.spawnPoints.Length >= 10,
                    "WaveSpawner has at least ten spawn points");
            }

            if (player != null)
            {
                Check(player.GetComponent<CharacterController>() != null, "player uses a CharacterController");
                Check(player.gameObject.layer == 2, "player is on the Ignore Raycast layer");
                Check(player.cameraPivot != null, "player camera pivot is wired");
                Check(player.playerCamera != null, "player camera is wired");
                Check(!player.IsSliding, "player starts not sliding");
                Check(!player.IsAiming, "player starts not aiming");
            }

            if (camera != null)
            {
                Check(camera.CompareTag("MainCamera"), "camera is tagged MainCamera");
                Check(camera.GetComponent<AudioListener>() != null, "camera has an AudioListener");
            }

            if (weapon != null)
            {
                Check(weapon.aimCamera != null, "weapon aim camera is wired");
                Check(weapon.player != null, "weapon player reference is wired");
                Check(weapon.muzzle != null, "weapon muzzle is wired");
                Check(weapon.muzzleFlash != null, "weapon muzzle flash is wired");
                Check(weapon.muzzleLight != null, "weapon muzzle light is wired");
                Check(weapon.tracer != null, "weapon tracer is wired");
                Check(weapon.audioSource != null, "weapon audio source is wired");
                Check(weapon.impactMaterial != null, "weapon impact material is wired");
            }

            if (hud != null)
            {
                Check(hud.playerHealth != null && hud.weapon != null && hud.gameManager != null &&
                      hud.waveSpawner != null, "HUD gameplay references are wired");
                Check(hud.healthText != null && hud.ammoText != null && hud.reserveText != null &&
                      hud.reloadText != null, "HUD health, magazine, reserve and reload text are wired");
                Check(hud.combatReadout != null && hud.combatReadout.anchorMin == Vector2.zero &&
                      hud.combatReadout.anchorMax == new Vector2(1f, 0f),
                    "HUD readout spans the bottom edge");
                Check(hud.combatReadout != null && hud.healthSegments != null && hud.healthSegments.Length > 0 &&
                      hud.ammoSegments != null && hud.ammoSegments.Length > 0 &&
                      System.Array.TrueForAll(hud.healthSegments, segment => segment != null &&
                          segment.sprite != null && segment.transform.IsChildOf(hud.combatReadout)) &&
                      System.Array.TrueForAll(hud.ammoSegments, segment => segment != null &&
                          segment.sprite != null && segment.transform.IsChildOf(hud.combatReadout)),
                    "health and magazine meters have wired segment graphics");
                Check(hud.waveText != null && hud.statusText != null && hud.scoreText != null,
                    "HUD wave/score widgets are wired");
                Check(hud.gameOverPanel != null && hud.gameOverScoreText != null && hud.hintText != null,
                    "HUD game-over widgets are wired");
                Check(hud.toastText != null, "HUD toast text is wired");
                Check(hud.comboText != null, "HUD combo text is wired");
                Check(hud.shotgunText != null, "HUD shotgun shell text is wired");
            }

            AmmoPickup[] pickups = Object.FindObjectsByType<AmmoPickup>(FindObjectsInactive.Exclude);
            Check(pickups.Length >= 4, "arena contains ammo crates");

            bool cratesWired = pickups.Length > 0;

            foreach (AmmoPickup pickup in pickups)
            {
                if (pickup.weapon == null || pickup.player == null || pickup.hud == null)
                {
                    cratesWired = false;
                    break;
                }
            }

            Check(cratesWired, "every ammo crate is wired to weapon, player and HUD");

            if (damageFlash != null)
            {
                Check(damageFlash.playerHealth != null, "damage flash is wired to player health");
                Check(damageFlash.flashImage != null, "damage flash image is wired");
            }

            if (hud != null)
            {
                Check(hud.hitMarkerGroup != null, "HUD hit marker is wired");
                Check(hud.player != null, "HUD is wired to the player controller");

                bool bossBarWired = hud.bossBarRoot != null && hud.bossBarFill != null &&
                    hud.bossNameText != null && hud.bossPhaseText != null &&
                    hud.bossPhasePips != null && hud.bossPhasePips.Length == 3;

                Check(bossBarWired, "HUD has a boss bar with name, phase label and three pips");
                Check(hud.bossBarRoot != null && !hud.bossBarRoot.activeSelf,
                    "the boss bar starts hidden");

                bool crosshairWired = hud.crosshairBars != null && hud.crosshairBars.Length == 4;

                if (crosshairWired)
                {
                    foreach (RectTransform bar in hud.crosshairBars)
                    {
                        if (bar == null)
                        {
                            crosshairWired = false;
                        }
                    }
                }

                Check(crosshairWired, "HUD crosshair bars are wired for spread animation");
            }

            Volume volume = Object.FindAnyObjectByType<Volume>();
            VolumeProfile profile = volume != null ? volume.sharedProfile : null;
            Check(profile != null && profile.components.All(effect => effect != null) &&
                profile.Has<Bloom>() && profile.Has<Vignette>() &&
                profile.Has<Tonemapping>() && profile.Has<ColorAdjustments>(),
                "post-processing profile has all four saved effects");

            ReflectionProbe yardProbe = GameObject.Find("Foundry Yard Reflection")?.GetComponent<ReflectionProbe>();
            Check(yardProbe != null && yardProbe.customBakedTexture is Cubemap &&
                RenderSettings.customReflectionTexture == yardProbe.customBakedTexture,
                "Foundry reflection probe and scene fallback share a baked cubemap");

            Camera playerCamera = Object.FindAnyObjectByType<Camera>();

            if (playerCamera != null)
            {
                Check(playerCamera.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing,
                    "player camera renders post-processing");
            }

            Debug.Log("[Validate] cooler-pass checks done.");

            if (waveSpawner != null)
            {
                GameObject[] variants =
                {
                    waveSpawner.trooperPrefab,
                    waveSpawner.runnerPrefab,
                    waveSpawner.bulwarkPrefab,
                    waveSpawner.marksmanPrefab,
                    waveSpawner.elitePrefab,
                    waveSpawner.exploderPrefab,
                };

                Check(variants.All(prefab => prefab != null), "all six enemy variants have prefabs");
                Check(variants.Where(prefab => prefab != null).Distinct().Count() == variants.Length,
                    "enemy variants each use a distinct prefab");
                Check(waveSpawner.enemyPrefab != null, "wave spawner has a fallback enemy prefab");

                string[] joints = { "Torso", "Head", "ArmL", "ArmR", "LegL", "LegR" };

                foreach (GameObject prefab in variants.Where(prefab => prefab != null))
                {
                    string name = prefab.name;

                    Check(prefab.GetComponent<EnemyAI>() != null, $"{name} has EnemyAI");
                    Check(prefab.GetComponent<EnemyHealth>() != null, $"{name} has EnemyHealth");
                    Check(prefab.GetComponent<CharacterController>() != null,
                        $"{name} has a CharacterController");
                    Check(prefab.GetComponent<EnemyAnimator>() != null,
                        $"{name} has an EnemyAnimator");
                    Animation authored = prefab.GetComponent<EnemyAnimator>()?.authored;
                    Check(authored != null && authored.GetClipCount() == 7,
                        $"{name} has all seven authored animation takes");

                    Transform model = prefab.transform.Find("Model");
                    Transform rig = model != null ? model.Find("Rig") : null;
                    Check(rig != null, $"{name} has an imported model rig");

                    if (rig != null)
                    {
                        Transform[] parts = rig.GetComponentsInChildren<Transform>(true);
                        Check(joints.All(joint => parts.Any(part => part.name == joint)),
                            $"{name} has all six animated joints");
                    }

                    Renderer[] prefabRenderers = prefab.GetComponentsInChildren<Renderer>();
                    Check(prefabRenderers.Length >= 8, $"{name} has a detailed multi-part model");

                    // Visual pieces must not carry colliders; only the controller should.
                    bool visualColliders = prefab.GetComponentsInChildren<Collider>()
                        .Any(collider => !ReferenceEquals(collider, prefab.GetComponent<CharacterController>()));
                    Check(!visualColliders, $"{name} visual pieces are collider-free");

                    EnemyRangedAttack ranged = prefab.GetComponent<EnemyRangedAttack>();
                    Check(ranged != null && ranged.projectileMaterial != null &&
                          ranged.telegraphMaterial != null,
                        $"{name} has ranged attack materials");

                    Check(prefab.GetComponent<EnemyExploder>() != null,
                        $"{name} can run as an exploder");
                }

                GameObject drone = waveSpawner.dronePrefab;
                EnemyAI droneAI = drone != null ? drone.GetComponent<EnemyAI>() : null;
                Check(droneAI != null && new SerializedObject(droneAI).FindProperty("hoverHeight").floatValue > 0f,
                    "wave spawner has a drone configured for flight");
                Check(drone != null && drone.GetComponent<EnemyRangedAttack>() != null &&
                      drone.GetComponent<EnemyHealth>() != null, "drone can fire and take damage");

                Check(waveSpawner.ammoCachePrefab != null, "wave spawner has an elite ammo cache prefab");
                Check(waveSpawner.healthCachePrefab != null, "wave spawner has a health cache prefab");

                Check(waveSpawner.bossPrefab != null, "wave spawner has The Warden boss prefab");

                if (waveSpawner.bossPrefab != null)
                {
                    ValidateBossPrefab(waveSpawner.bossPrefab);
                }

                if (waveSpawner.healthCachePrefab != null)
                {
                    HealthPickup heal = waveSpawner.healthCachePrefab.GetComponent<HealthPickup>();
                    Check(heal != null, "health cache prefab has a HealthPickup");
                    Check(heal != null && heal.HealAmount > 0f, "health cache prefab carries heal");
                }

                if (waveSpawner.ammoCachePrefab != null)
                {
                    AmmoPickup cache = waveSpawner.ammoCachePrefab.GetComponent<AmmoPickup>();
                    Check(cache != null, "ammo cache prefab has an AmmoPickup");
                    Check(cache != null && cache.AmmoAmount > 0, "ammo cache prefab carries ammo");
                }
            }

            Weapon sceneWeapon = Object.FindAnyObjectByType<Weapon>();

            if (sceneWeapon != null)
            {
                Transform weaponModel = sceneWeapon.transform.Find("Model");
                Transform[] weaponParts = weaponModel != null
                    ? weaponModel.GetComponentsInChildren<Transform>(true)
                    : new Transform[0];

                Check(weaponModel != null && weaponParts.Length > 20,
                    "weapon has a detailed multi-part model");
                Check(weaponParts.Any(part => part.name == "MuzzleBrake"),
                    "weapon model has muzzle detail");
                Check(weaponParts.Any(part => part.name == "StatusGlow"),
                    "weapon model has a charge strip");
                Check(!weaponParts.Any(part => part.name == "OpticTube"),
                    "rifle optic has no solid tube to block the sight picture");
                Check(weaponParts.Any(part => part.name == "OpticFrameTop"),
                    "rifle optic is an open sight frame");
                Check(sceneWeapon.sightModel != null && sceneWeapon.sightDot != null &&
                      sceneWeapon.sightDot.IsChildOf(sceneWeapon.sightModel),
                    "aim calibration uses the rendered optic dot");
                Check(sceneWeapon.viewAnimation != null &&
                      sceneWeapon.viewAnimation.GetClipCount() == FoundryAssets.PlayerNames.Length &&
                      sceneWeapon.viewAnimation.GetClip("Inspect") != null,
                    "weapon has all Foundry handling clips, including inspect");
                if (sceneWeapon.viewAnimation != null)
                {
                    AnimationClip[] clips = AnimationUtility.GetAnimationClips(sceneWeapon.viewAnimation.gameObject);
                    Check(clips.All(clip => AnimationUtility.GetCurveBindings(clip).All(curve =>
                        !curve.path.EndsWith("/Slide") && !curve.path.EndsWith("/Pump"))),
                        "handling clips leave runtime slide and pump controls unbound");
                }
                Check(sceneWeapon.SlideWired && sceneWeapon.slide != null,
                    "weapon has an animated bolt");
                Check(sceneWeapon.shotgunMuzzle != null && sceneWeapon.shotgunFlash != null &&
                      sceneWeapon.shotgunLight != null,
                    "underbarrel shotgun muzzle and flash are wired");
                Check(sceneWeapon.pump != null && sceneWeapon.PumpWired,
                    "underbarrel shotgun has an animated pump");
                Check(sceneWeapon.explosionMaterial != null,
                    "weapon has an explosion material");
            }

            // --- arena layout ------------------------------------------------------
            GameObject[] platforms = FindArenaObjects("Platform ", false);
            GameObject[] ramps = FindArenaObjects("Ramp ", false);
            int perimeterWalls = new[] { "Wall North", "Wall South", "Wall East", "Wall West" }
                .Count(name => FindArenaObjects(name, true).Length == 1);

            Check(platforms.Length == 2, "arena has two loading docks");
            Check(ramps.Length == 4, "both docks have north and south ramps");
            BoxCollider bridge = FindArenaObjects("Transfer Bridge", true).FirstOrDefault()?.GetComponent<BoxCollider>();
            Check(bridge != null, "transfer bridge has walkable collision");
            CharacterController bossBody = waveSpawner?.bossPrefab?.GetComponent<CharacterController>();
            BoxCollider ground = FindArenaObjects("Ground", true).FirstOrDefault()?.GetComponent<BoxCollider>();
            Check(bridge != null && bossBody != null && ground != null &&
                bridge.bounds.min.y - ground.bounds.max.y >= bossBody.height + bossBody.skinWidth,
                "the Warden has headroom under the transfer bridge");
            Check(FindArenaObjects("Furnace Shell", true).Length == 1, "arena has a furnace");
            Check(perimeterWalls == 4, "arena has four perimeter walls");

            // Spawn points must be in open ground: not inside a wall or a platform.
            if (waveSpawner != null && waveSpawner.spawnPoints != null)
            {
                Check(waveSpawner.spawnPoints.Length >= 10, "arena has at least ten spawn points");

                bool allClear = true;

                foreach (Transform point in waveSpawner.spawnPoints)
                {
                    if (point == null)
                    {
                        allClear = false;
                        continue;
                    }

                    // Include tall boss spawns and the full height of airborne drones.
                    if (Physics.CheckCapsule(point.position + Vector3.up * 1.1f,
                        point.position + Vector3.up * 4.5f, 1f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                    {
                        allClear = false;
                    }

                    if (Mathf.Abs(point.position.x) > 21f || Mathf.Abs(point.position.z) > 21f)
                    {
                        allClear = false;
                    }
                }

                Check(allClear, "every spawn point sits in open ground");
            }

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            Check(buildScenes.Length > 0 && buildScenes[0].path == ShooterSceneBuilder.ScenePath,
                "arena is the first scene in build settings");

            Debug.Log($"[Validate] Finished: {checks - failures}/{checks} checks passed, {failures} failed.");
            Exit(failures == 0 ? 0 : 1);
        }

        /// <summary>
        /// Structural checks for The Warden's prefab: it must be a real boss rig
        /// (own controller, authored clips, boss-sized collider) and not a rescaled grunt.
        /// </summary>
        private static void ValidateBossPrefab(GameObject boss)
        {
            BossController controller = boss.GetComponent<BossController>();
            BossAnimator animator = boss.GetComponent<BossAnimator>();

            Check(controller != null, "the boss has a BossController");
            Check(animator != null, "the boss has a BossAnimator");
            Check(boss.GetComponent<EnemyHealth>() != null, "the boss has EnemyHealth");
            Check(boss.GetComponent<EnemyAI>() == null, "the boss does not reuse the grunt AI");
            Check(boss.GetComponent<EnemyAnimator>() == null, "the boss does not reuse the sine animator");

            CharacterController body = boss.GetComponent<CharacterController>();

            if (body != null)
            {
                Check(body.height >= 3.5f && body.radius >= 0.8f,
                    "the boss collider is boss-sized (3.5 m+ tall, 0.8 m+ wide)");
                Check(Mathf.Abs(body.center.y - body.height * 0.5f) < 0.1f,
                    "the boss collider is centred on its body");
            }
            else
            {
                Check(false, "the boss has a CharacterController");
            }

            Transform rig = boss.transform.Find("Model/Rig");
            Check(rig != null, "the boss has an imported model rig");

            if (rig != null)
            {
                Check(rig.GetComponent<Animation>() != null, "the boss rig carries an Animation component");

                Transform[] parts = rig.GetComponentsInChildren<Transform>(true);

                // These are the joints the authored clips bind against.
                string[] joints = { "Torso", "Head", "ArmL", "ArmR", "LegL", "LegR",
                    "KneeL", "KneeR", "ElbowL", "ElbowR" };
                string missing = string.Join(", ", joints.Where(joint =>
                    !parts.Any(part => part.name == joint)));

                Check(missing.Length == 0,
                    "the boss rig exposes torso, head, arms, thighs, knees and elbows" +
                    (missing.Length == 0 ? string.Empty : $"; missing: {missing}"));

                Check(rig.GetComponentsInChildren<Renderer>().Length >= 40,
                    "the boss model is a detailed multi-part build");
                Check(parts.Any(part => part.name == "ChestCoreGlow" && part.GetComponent<Renderer>() != null),
                    "the Warden's exposed core has a glow renderer");
            }

            if (animator != null)
            {
                bool clipsWired = animator.idle != null && animator.walk != null &&
                    animator.slam != null && animator.volley != null && animator.roar != null &&
                    animator.hit != null && animator.death != null;

                Check(clipsWired, "all seven authored boss clips are wired");
            }

            Check(controller != null && controller.ringMaterial != null && controller.boltMaterial != null &&
                  controller.sparkMaterial != null, "the boss has telegraph, bolt and spark materials");
            Check(controller != null && controller.summonPrefabs != null && controller.summonPrefabs.Length >= 2 &&
                  controller.summonPrefabs.All(prefab => prefab != null), "the boss can summon wave enemies");

            bool visualColliders = boss.GetComponentsInChildren<Collider>()
                .Any(collider => !ReferenceEquals(collider, body));
            Check(!visualColliders, "the boss visual pieces are collider-free");
        }

        /// <summary>
        /// Finds scene objects by exact name or by name prefix.
        /// </summary>
        private static GameObject[] FindArenaObjects(string nameOrPrefix, bool exact)
        {
            return Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include)
                .Where(gameObject => gameObject != null &&
                    (exact ? gameObject.name == nameOrPrefix : gameObject.name.StartsWith(nameOrPrefix)))
                .ToArray();
        }

        private static void Check(bool condition, string description)
        {
            checks++;

            if (condition)
            {
                Debug.Log($"[Validate] PASS — {description}");
                return;
            }

            failures++;
            Debug.LogError($"[Validate] FAIL — {description}");
        }

        private static void Exit(int code)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }
    }
}
