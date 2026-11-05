# Items

Generated from the live item database (2026-10-20). Effects are the item action components and their numbers.

## AIRLINE FOOD
- use 1.2s, mass 5 (prefab Airplane Food)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.4, OnConsumed=True)
- RestoreHunger (restorationAmount=0.4, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## ANTI-ROPE SPOOL
- mass 5 (prefab Anti-Rope Spool)
- parts: RopeSpool, ItemPhysicsSyncer, RopeTier, ItemUseFeedback, LootData, ItemCooking, ItemImpactSFX, PhotonCleanupHelper, Antigrav

## ANTIDOTE
- uses 3, use 2.0s, mass 5 (prefab Antidote)
- PlayAnimation (animationName=PlayerEat)
- ModifyStatus (statusType=Poison, changeAmount=-0.35, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.1, ifSkeleton=False, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, Breakable, ItemCooking

## GREEN CRISPBERRY
- use 1.2s, mass 5 (prefab Apple Berry Green)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- InflictPoison (inflictionTime=4.0, poisonPerSecond=0.025, delay=2.0, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ColorblindVariant, ItemCooking

## RED CRISPBERRY
- use 1.2s, mass 5 (prefab Apple Berry Red)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## YELLOW CRISPBERRY
- use 1.2s, mass 5 (prefab Apple Berry Yellow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.1, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ColorblindVariant

## BACKPACK
- mass 50 (prefab Backpack)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, PhotonCleanupHelper, Backpack, ItemBackpackVisuals, CenterOfMass, BackPackAudio, BackpackStabilizer

## BANDAGES
- use 4.0s, mass 5 (prefab Bandages)
- ModifyStatus (statusType=Injury, changeAmount=-0.3, ifSkeleton=False, OnCastFinished=True)
- PlayAnimation (animationName=playerEat)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## BEEHIVE
- mass 5 (prefab Beehive)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Beehive, Breakable, ItemImpactSFX

## BLUE BERRYNANA
- use 1.2s, mass 5 (prefab Berrynana Blue)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- ConsumeAndSpawn (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ColorblindVariant

## BROWN BERRYNANA
- use 1.2s, mass 5 (prefab Berrynana Brown)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- GiveExtraStamina (amount=0.1, OnCastFinished=True)
- ConsumeAndSpawn (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ColorblindVariant

## PINK BERRYNANA
- use 1.2s, mass 5 (prefab Berrynana Pink)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- InflictPoison (inflictionTime=6.0, poisonPerSecond=0.025, delay=2.0, OnConsumed=True)
- ConsumeAndSpawn (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ColorblindVariant, ItemCooking

## YELLOW BERRYNANA
- use 1.2s, mass 5 (prefab Berrynana Yellow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- ConsumeAndSpawn (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## BING BONG
- use 0.2s, mass 5 (prefab BingBong)
- AskBingBong (debugCycle=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemUseFeedback, ItemImpactSFX, BingBongsVisuals, BingBong, BingBongMouth, ItemCooking, PhotonCleanupHelper

## BINOCULARS
- use 0.2s, mass 5 (prefab Binoculars)
- PlayAnimation (animationName=PlayerEat)
- ShowBinocularOverlay (binocularsActive=False, isProp=False, OnCastFinished=True)
- Actions_Binoculars (scrollSpeed=2.0, scrollSpeedButton=35.0)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemRenderFeatureManager

## BUGLE
- mass 5 (prefab Bugle)
- PlayAnimation (animationName=PlayerEat)
- parts: SFX_PlayOneShot, ItemImpactSFX, BugleEventProc, BugleSFX, ItemCooking, LootData, PhotonCleanupHelper

## BUGLE OF FRIENDSHIP
- mass 5 (prefab Bugle_Magic)
- ApplyMassAffliction (radius=35.0, ignoreCaster=True)
- PlayAnimation (animationName=PlayerEat)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, MagicBugle, ItemImpactSFX, BugleEventProc, BugleSFX

## CHAIN LAUNCHER
- uses 1, use 0.8s, mass 5 (prefab ChainShooter)
- ReduceUses (consumeOnFullyUsed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, VineShooter, ItemCooking, ItemImpactSFX

## PITON
- use 2.0s, mass 5 (prefab ClimbingSpike)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemCooking, ClimbingSpikeComponent, ItemImpactSFX

## BLACK CLUSTERBERRY
- use 1.2s, mass 5 (prefab Clusterberry Black)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.2, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## RED CLUSTERBERRY
- use 1.2s, mass 5 (prefab Clusterberry Red)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Injury, changeAmount=-0.2, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ColorblindVariant

## YELLOW CLUSTERBERRY
- use 1.2s, mass 5 (prefab Clusterberry Yellow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.1, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ColorblindVariant

## GREEN CLUSTERBERRY
- use 1.2s, mass 5 (prefab Clusterberry_UNUSED)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=-0.3, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## COMPASS
- mass 5 (prefab Compass)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX

## CURE-ALL
- uses 3, use 2.0s, mass 5 (prefab Cure-All)
- PlayAnimation (animationName=PlayerEat)
- ModifyStatus (statusType=Poison, changeAmount=-0.35, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Injury, changeAmount=-0.35, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Drowsy, changeAmount=-0.35, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Cold, changeAmount=-0.35, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.35, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Hunger, changeAmount=-0.2, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Curse, changeAmount=-0.05, ifSkeleton=False, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- AddOrRemoveThorns (thornCount=-5, specificBodyPart=False, location=Hip, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, Breakable, ItemCooking

## CURSED SKULL
- use 1.0s, mass 5 (prefab Cursed Skull)
- ApplyMassAffliction (radius=900.0, ignoreCaster=True, OnCastFinished=True)
- Die (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, CursedSkullVFX, ItemUseFeedback, ItemImpactSFX, ItemCooking

## EGG
- use 1.2s, mass 5 (prefab Egg)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, CenterOfMass, ItemImpactSFX

## ENERGY DRINK
- use 1.2s, mass 5 (prefab Energy Drink)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- ApplyAffliction (OnConsumed=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.3, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Drowsy, changeAmount=-1.0, ifSkeleton=False, OnCastFinished=True)
- Spawn (OnConsumed=True)
- ApplyAffliction (OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## STICK
- mass 5 (prefab FireWood)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, FireWoodItem

## FIRST AID KIT
- use 5.0s, mass 5 (prefab FirstAidKit)
- ModifyStatus (statusType=Injury, changeAmount=-1.0, ifSkeleton=False, OnConsumed=True)
- PlayAnimation (animationName=playerEat)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=-1.0, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## CHECKPOINT FLAG
- use 2.0s, mass 5 (prefab Flag_Plantable_Checkpoint)
- Consume (OnCastFinished=True)
- Actions_DefaultConstructActions
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, CheckpointConstructable, ItemCooking

## BASKETBALL
- use 1.0s, mass 5 (prefab Basketball)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, Basketball, Bonkable, ItemCooking

## FLARE
- uses 1, use 1.0s, mass 5 (prefab Flare)
- PlayAnimation (animationName=playerEat)
- Flare (OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Flare, TrackableNetworkObject, ItemUseFeedback, ItemImpactSFX, ItemCooking

## GRANOLA BAR
- use 1.2s, mass 5 (prefab Granola Bar)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.2, OnConsumed=True)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## GUIDEBOOK
- use 0.2s, mass 5 (prefab Guidebook)
- Guidebook (OnCastFinished=True)
- GuidebookScroll
- parts: ItemParticles, ItemPhysicsSyncer, LootData, PhotonCleanupHelper, Guidebook, ItemImpactSFX, ItemCooking

## HEAT PACK
- use 2.0s, mass 5 (prefab Heat Pack)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- ApplyAffliction (OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemUseFeedback, ItemCooking

## COCONUT
- use 1.0s, mass 5 (prefab Item_Coconut)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Breakable, EventOnItemCollision, ItemImpactSFX, Bonkable

## BALLOON BUNCH
- use 1.0s, mass 1 (prefab BalloonBunch)
- Consume (OnCastFinished=True)
- Balloon (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, Balloon, Antigrav, ItemCooking

## HONEYCOMB
- use 1.5s, mass 5 (prefab Item_Honeycomb)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- PlayAnimation (animationName=PlayerEat)
- GiveExtraStamina (amount=0.5, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## BERRYNANA PEEL
- use 1.2s, mass 5 (prefab Berrynana Peel Pink Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, EventOnItemCollision, ItemImpactSFX, CenterOfMass, BananaPeel, ColorblindVariant

## PURPLE KINGBERRY
- use 1.2s, mass 5 (prefab Kingberry Purple)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.35, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ColorblindVariant

## YELLOW KINGBERRY
- use 1.2s, mass 5 (prefab Kingberry Yellow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- InflictPoison (inflictionTime=10.0, poisonPerSecond=0.025, delay=3.0, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ColorblindVariant, ItemCooking

## LANTERN
- use 0.5s, mass 5 (prefab Lantern)
- PlayAnimation (animationName=PlayerEat)
- LightLantern (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Lantern, ItemImpactSFX, ItemCooking, GloomSafeZone

## FAERIE LANTERN
- use 0.5s, mass 5 (prefab Lantern_Faerie)
- PlayAnimation (animationName=PlayerEat)
- LightLantern (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Lantern, ItemImpactSFX, ItemCooking, GloomSafeZone

## BIG LOLLIPOP
- use 3.0s, mass 5 (prefab Lollipop)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ApplyAffliction (OnCastFinished=True)
- ApplyAffliction (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## MAGIC BEAN
- mass 5 (prefab MagicBean)
- parts: ItemParticles, ItemPhysicsSyncer, ItemOptimizer, PhotonCleanupHelper, MagicBean, ItemImpactSFX

## MARSHMALLOW
- use 1.0s, mass 5 (prefab Marshmallow)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- Consume (OnCastFinished=True)
- PlayAnimation (animationName=PlayerEat)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## ANCIENT IDOL
- mass 50 (prefab AncientIdol)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, BingBongShieldWhileHolding, ItemCooking

## CACTUS
- mass 5 (prefab CactusBall)
- parts: ItemParticles, ItemPhysicsSyncer, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, CactusBall

## SCROLL
- use 1.0s, mass 5 (prefab GuidebookPageScroll Variant)
- SpawnGuidebookPage (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_0_Intro)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## WEIRD SHROOM
- use 1.2s, mass 5 (prefab Mushroom Glow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ApplyAffliction (OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_2_Campfire)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_3_Revival)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_12_Crashout)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## COCONUT HALF
- use 1.2s, mass 5 (prefab Item_Coconut_half)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- PlayAnimation (animationName=PlayerEat)
- ModifyStatus (statusType=Hot, changeAmount=-0.3, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab Kingberry Green)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ItemCooking

## BIG EGG
- use 1.2s, mass 5 (prefab NestEgg)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Breakable, ItemImpactSFX

## PANDORA'S LUNCHBOX
- uses 3, use 1.2s, mass 5 (prefab PandorasBox)
- PlayAnimation (animationName=PlayerEat)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- ApplyAffliction (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemVFX, ItemCooking

## PASSPORT
- use 0.5s, mass 5 (prefab Passport)
- Passport (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemUseFeedback

## SCORCHBERRY
- use 1.2s, mass 5 (prefab Pepper Berry)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=0.25, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## PIRATE'S COMPASS
- mass 5 (prefab Pirate Compass)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX

## PORTABLE STOVE
- use 2.0s, mass 5 (prefab PortableStovetopItem)
- Consume (OnCastFinished=True)
- Actions_DefaultConstructActions
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Constructable, ItemCooking, CenterOfMass, ItemImpactSFX

## ROPE CANNON
- uses 1, use 0.8s, mass 5 (prefab RopeShooter)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, RopeShooter, ItemCooking, ItemImpactSFX

## ANTI-ROPE CANNON
- uses 1, use 0.8s, mass 5 (prefab RopeShooterAnti)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, RopeShooter, ItemCooking, ItemImpactSFX, Antigrav

## ROPE SPOOL
- mass 5 (prefab RopeSpool)
- parts: RopeSpool, ItemPhysicsSyncer, RopeTier, ItemUseFeedback, LootData, ItemCooking, ItemImpactSFX, PhotonCleanupHelper

## SCOUT COOKIES
- uses 4, use 1.2s, mass 5 (prefab ScoutCookies)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- GiveExtraStamina (amount=0.1, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## SCOUT EFFIGY
- use 2.0s, mass 5 (prefab ScoutEffigy)
- Actions_DefaultConstructActions
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ScoutEffigy, ItemCooking

## SHELF FUNGUS
- mass 5 (prefab ShelfShroom)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ShelfShroom, ItemImpactSFX

## CONCH
- use 1.0s, mass 5 (prefab Shell Big)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX

## BLOWGUN
- uses 1, use 1.0s, mass 5 (prefab HealingDart Variant)
- RaycastDart (maxDistance=200.0, dartCollisionSize=0.3, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemCooking

## SPORTS DRINK
- use 1.2s, mass 5 (prefab Sports Drink)
- PlayAnimation (animationName=Drink)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.3, OnConsumed=True)
- ModifyStatus (statusType=Hot, changeAmount=-2.0, ifSkeleton=False, OnCastFinished=True)
- GiveExtraStamina (amount=0.15, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemUseFeedback, ItemCooking

## STONE
- mass 5 (prefab Stone)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Stone

## TRAIL MIX
- use 1.2s, mass 5 (prefab TrailMix)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.1, OnConsumed=True)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## WARP COMPASS
- uses 3, use 3.0s, mass 5 (prefab Warp Compass)
- PlayAnimation (animationName=)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- WarpToRandomPlayer (minimumDistance=12.0, restoreUsesOnFailure=True, OnCastFinished=True)
- WarpRandomly (minimumDistance=12.0, restoreUsesOnFailure=True, minRaycastRelativeStartY=100.0, maxRaycastRelativeStartY=200.0, minRaycastStartX=-100.0, maxRaycastStartX=100.0, raycastRelativeStartZ=-100.0, minDistanceFromCharacter=30.0)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, WarpCompassVFX

## ORANGE WINTERBERRY
- use 1.2s, mass 5 (prefab Winterberry Orange)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.3, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## YELLOW WINTERBERRY
- use 1.2s, mass 5 (prefab Winterberry Yellow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- GiveExtraStamina (amount=0.35, OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.5, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Injury, changeAmount=-0.2, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX, ColorblindVariant

## SCOUTMASTER'S BUGLE
- uses 1, use 5.0s, mass 5 (prefab Bugle_Scoutmaster Variant)
- PlayAnimation (animationName=PlayerEat)
- MoraleBoost (boostRadius=-1.0, baselineStaminaBoost=1.0, staminaBoostPerAdditionalScout=0.0, OnCastFinished=True)
- CallScoutmaster (forcedChaseTime=120.0, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, BugleEventProc, BugleSFX, ItemCooking

## MEGAPHONE
- mass 5 (prefab Megaphone)
- parts: ItemImpactSFX

## BOUNCE FUNGUS
- mass 5 (prefab BounceShroom)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ShelfShroom, ItemImpactSFX

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## MEDICINAL ROOT
- use 2.0s, mass 5 (prefab MedicinalRoot)
- PlayAnimation (animationName=PlayerEat)
- ModifyStatus (statusType=Poison, changeAmount=-0.25, ifSkeleton=False, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Injury, changeAmount=-0.1, ifSkeleton=False, OnCastFinished=True)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=-0.2, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_1_Mushrooms)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## CHUBBY SHROOM
- use 1.2s, mass 5 (prefab Mushroom Chubby)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## CLUSTER SHROOM
- use 1.2s, mass 5 (prefab Mushroom Cluster Poison)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- InflictPoison (inflictionTime=16.0, poisonPerSecond=0.025, delay=10.0, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_6_BodyHeat)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_10_Sleepy)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_11_Awake)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## CLUSTER SHROOM
- use 1.2s, mass 5 (prefab Mushroom Cluster)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## BUGLE SHROOM
- use 1.2s, mass 5 (prefab Mushroom Lace Poison)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- Consume (OnCastFinished=True)
- InflictPoison (inflictionTime=8.0, poisonPerSecond=0.025, delay=10.0, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## REMEDY FUNGUS
- mass 1 (prefab HealingPuffShroom)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ShelfShroom, ItemImpactSFX

## BERRYNANA PEEL
- use 1.2s, mass 5 (prefab Berrynana Peel Blue Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, EventOnItemCollision, ItemImpactSFX, CenterOfMass, BananaPeel, ColorblindVariant

## BERRYNANA PEEL
- use 1.2s, mass 5 (prefab Berrynana Peel Brown Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, EventOnItemCollision, ItemImpactSFX, CenterOfMass, BananaPeel, ColorblindVariant

## BUGLE SHROOM
- use 1.2s, mass 5 (prefab Mushroom Lace)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## BERRYNANA PEEL
- use 1.2s, mass 5 (prefab Berrynana Peel Yellow)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, EventOnItemCollision, ItemImpactSFX, CenterOfMass, BananaPeel

## TICK
- use 2.0s, mass 5 (prefab Bugfix)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.2, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, BugPhobia

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_13_FirstTeams)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## BUTTON SHROOM
- use 1.2s, mass 5 (prefab Mushroom Normie Poison)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- InflictPoison (inflictionTime=12.0, poisonPerSecond=0.025, delay=10.0, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## PARASOL
- use 0.2s, mass 5 (prefab Parasol)
- Parasol (OnCastFinished=True)
- parts: Parasol, ItemImpactSFX, ItemUseFeedback, LootData, PhotonCleanupHelper

## FLYING DISC
- mass 5 (prefab Frisbee)
- parts: ItemParticles, ItemPhysicsSyncer, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, Frisbee, Bonkable

## RESCUE CLAW
- uses 3, use 0.2s, mass 5 (prefab RescueHook)
- ReduceUses (consumeOnFullyUsed=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemCooking, ItemImpactSFX, RescueHook, RescueHookSFX

## ALOE VERA
- use 1.2s, mass 5 (prefab AloeVera)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.5, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## BUTTON SHROOM
- use 1.2s, mass 5 (prefab Mushroom Normie)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## GOLD PRICKLEBERRY
- use 1.2s, mass 5 (prefab Prickleberry_Gold)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.1, ifSkeleton=False, OnCastFinished=True)
- ModifyStatus (statusType=Injury, changeAmount=-0.1, ifSkeleton=False, OnCastFinished=True)
- AddOrRemoveThorns (thornCount=2, specificBodyPart=True, location=Head, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemImpactSFX, ItemUseFeedback, EventOnItemCollision, ColorblindVariant, ItemCooking, PhotonCleanupHelper

## SUNSCREEN
- uses 3, use 0.5s, mass 5 (prefab Sunscreen)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- Spawn (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemCooking

## BALLOON
- use 1.0s, mass 1 (prefab Balloon)
- Consume (OnCastFinished=True)
- Balloon (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, Balloon, Antigrav, ItemCooking

## DYNAMITE
- uses 1, use 1.0s, mass 5 (prefab Dynamite)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, TrackableNetworkObject, ItemImpactSFX, Dynamite, ItemCooking, DisableBasedOnRunSettings, HashGridObject

## SCOUT CANNON
- use 1.5s, mass 5 (prefab ScoutCannonItem)
- Actions_DefaultConstructActions
- Consume
- ConstructableScoutCannonScroll (angleAmount=5.0, maxAngle=30.0)
- parts: ItemParticles, Constructable, ItemCooking, ItemImpactSFX, ItemPhysicsSyncer, LootData, CenterOfMass, PhotonCleanupHelper

## RED PRICKLEBERRY
- use 1.2s, mass 5 (prefab Prickleberry_Red)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- RestoreHunger (restorationAmount=0.15, OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.1, ifSkeleton=False, OnCastFinished=True)
- AddOrRemoveThorns (thornCount=2, specificBodyPart=True, location=Head, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemImpactSFX, ItemUseFeedback, EventOnItemCollision, ItemCooking, PhotonCleanupHelper

## TORCH
- use 1.2s, mass 5 (prefab Torch)
- LightLantern (OnCastFinished=True)
- PlayAnimation (animationName=PlayerEat)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, Lantern, ItemImpactSFX

## NAPBERRY
- use 1.2s, mass 5 (prefab Napberry)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- ClearAllStatus (excludeCurse=True, OnConsumed=True)
- ModifyStatus (statusType=Drowsy, changeAmount=1.0, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback

## SCORPION
- use 1.2s, mass 5 (prefab Scorpion)
- Consume (OnCastFinished=True)
- RestoreHunger (restorationAmount=0.1, OnConsumed=True)
- PlayAnimation (animationName=PlayerEat)
- parts: Scorpion, MobItem, RotateTransformOnPickup, BugPhobia, MobItemPhysicsSyncer, ItemUseFeedback, DisableBasedOnRunSettings, PhotonCleanupHelper

## STRANGE GEM
- mass 5 (prefab Strange Gem)
- PlayAnimation (animationName=PlayerEat)
- StrangeGem
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, AmuletBase

## WARP COMPASS
- uses 1, use 3.0s, mass 5 (prefab Cheat Compass)
- PlayAnimation (animationName=)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- WarpToBiome (segmentToWarpTo=Caldera, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, WarpCompassVFX

## BIRD
- use 1.2s, mass 5 (prefab EggTurkey)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.2, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## THE BOOK OF BONES
- uses 1, use 2.0s, mass 5 (prefab BookOfBones)
- BecomeSkeleton (OnCastFinished=True)
- ClearAllStatus (excludeCurse=True, OnCastFinished=True)
- ModifyStatus (statusType=Curse, changeAmount=0.5, ifSkeleton=True, OnCastFinished=True)
- ModifyStatus (statusType=Curse, changeAmount=-0.25, ifSkeleton=False, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Action_BookOfBonesAnim, ItemUseFeedback, CursedSkullVFX

## LOC: NAME_CLIMBING CHALK
- uses 1, use 2.0s, mass 5 (prefab ClimbingChalk)
- ApplyAffliction
- parts: ItemParticles, ItemPhysicsSyncer, LootData

## CLOUD FUNGUS
- mass 5 (prefab CloudFungus)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, CloudFungus

## BISHOP
- mass 5 (prefab C_Bishop_f Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Bishop_f)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Bishop_m Variant)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Bishop_m)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## KING
- mass 5 (prefab C_King Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_King)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## BING BONG
- use 0.2s, mass 5 (prefab BingBong_Prop Variant)
- AskBingBong (debugCycle=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemUseFeedback, ItemImpactSFX, BingBongsVisuals, BingBong, BingBongMouth, ItemCooking, PhotonCleanupHelper

## BINOCULARS
- mass 5 (prefab Binoculars_Prop)
- PlayAnimation (animationName=PlayerEat)
- ShowBinocularOverlay (binocularsActive=False, isProp=True, OnCastFinished=True)
- Actions_Binoculars (scrollSpeed=2.0, scrollSpeedButton=35.0)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemRenderFeatureManager

## BUGLE
- mass 5 (prefab Bugle_Prop Variant)
- PlayAnimation (animationName=PlayerEat)
- parts: SFX_PlayOneShot, ItemImpactSFX, BugleEventProc, BugleSFX, ItemCooking, LootData, PhotonCleanupHelper

## BISHOP
- mass 5 (prefab C_Bishop B)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## BISHOP
- mass 5 (prefab C_Bishop W)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## KING
- mass 5 (prefab C_King B)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## KING
- mass 5 (prefab C_King W)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## KNIGHT
- mass 5 (prefab C_Knight B)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## KNIGHT
- mass 5 (prefab C_Knight W)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## PAWN
- mass 5 (prefab C_Pawn B)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## PAWN
- mass 5 (prefab C_Pawn W)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## QUEEN
- mass 5 (prefab C_Queen B)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## QUEEN
- mass 5 (prefab C_Queen W)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## ROOK
- mass 5 (prefab C_Rook B)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## ROOK
- mass 5 (prefab C_Rook W)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## BIG LOLLIPOP
- mass 5 (prefab Lollipop_Prop)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05)
- Consume
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX

## KNIGHT
- mass 5 (prefab C_Knight Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Knight)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Pawn_f Variant)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Pawn_f)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## PAWN
- mass 5 (prefab C_Pawn_m Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Pawn_m)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## QUEEN
- mass 5 (prefab C_Queen Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Queen)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Rook_f Variant)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Rook_f)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## ROOK
- mass 5 (prefab C_Rook_m Variant)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ChessStabilizer

## GREEN KINGBERRY
- use 1.2s, mass 5 (prefab C_Rook_m)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=0.05, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, EventOnItemCollision, ItemImpactSFX

## FORTIFIED MILK
- use 0.5s, mass 5 (prefab FortifiedMilk)
- PlayAnimation (animationName=Drink)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Hot, changeAmount=-0.5, ifSkeleton=False, OnCastFinished=True)
- RestoreHunger (restorationAmount=0.1, OnConsumed=True)
- ApplyAffliction (OnConsumed=True)
- ModifyStatus (statusType=Injury, changeAmount=-1.0, ifSkeleton=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemUseFeedback, ItemCooking

## HOT DOG
- use 1.0s, mass 5 (prefab Glizzy_CattailVariant)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- PlayAnimation (animationName=PlayerEat)
- GiveExtraStamina (amount=0.2, OnCastFinished=True)
- TryHotDogAchievement (OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## HOT DOG
- use 1.0s, mass 5 (prefab Glizzy)
- RestoreHunger (restorationAmount=0.3, OnCastFinished=True)
- Consume (OnCastFinished=True)
- PlayAnimation (animationName=PlayerEat)
- GiveExtraStamina (amount=0.2, OnCastFinished=True)
- TryHotDogAchievement (OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## MANDRAKE
- use 3.0s, mass 5 (prefab Mandrake)
- PlayAnimation (animationName=PlayerEat)
- Consume (OnCastFinished=True)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Numb (numbAmount=60.0, OnConsumed=True)
- ModifyStatus (statusType=Curse, changeAmount=-0.25, ifSkeleton=False, OnConsumed=True)
- ThrowAchievement (achievementType=CryptogastronomyBadge, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, Mandrake, TrackableNetworkObject, ItemCooking, DisableBasedOnRunSettings

## MEDICINAL ROOT
- use 2.0s, mass 5 (prefab Mandrake_Hidden)
- PlayAnimation (animationName=PlayerEat)
- ModifyStatus (statusType=Poison, changeAmount=-0.25, ifSkeleton=False, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Injury, changeAmount=-0.1, ifSkeleton=False, OnCastFinished=True)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- ModifyStatus (statusType=Poison, changeAmount=-0.2, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking, DisableBasedOnRunSettings

## SCOUT COOKIES
- uses 4, use 1.2s, mass 5 (prefab ScoutCookies_Vanilla)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- GiveExtraStamina (amount=0.1, OnCastFinished=True)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX

## BLUE SHROOMBERRY
- use 1.2s, mass 5 (prefab Shroomberry_Blue)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- RandomMushroomEffect (mushroomTypeIndex=3, useDebugEffect=False, debugEffect=9, fartForce=1000.0, OnConsumed=True)
- ModifyStatus (statusType=Spores, changeAmount=0.05, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## GREEN SHROOMBERRY
- use 1.2s, mass 5 (prefab Shroomberry_Green)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- RandomMushroomEffect (mushroomTypeIndex=2, useDebugEffect=False, debugEffect=9, fartForce=1000.0, OnConsumed=True)
- ModifyStatus (statusType=Spores, changeAmount=0.05, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## PURPLE SHROOMBERRY
- use 1.2s, mass 5 (prefab Shroomberry_Purple)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- RandomMushroomEffect (mushroomTypeIndex=4, useDebugEffect=False, debugEffect=9, fartForce=1000.0, OnConsumed=True)
- ModifyStatus (statusType=Spores, changeAmount=0.05, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## RED SHROOMBERRY
- use 1.2s, mass 5 (prefab Shroomberry_Red)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- RandomMushroomEffect (mushroomTypeIndex=0, useDebugEffect=False, debugEffect=9, fartForce=1000.0, OnConsumed=True)
- ModifyStatus (statusType=Spores, changeAmount=0.05, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## YELLOW SHROOMBERRY
- use 1.2s, mass 5 (prefab Shroomberry_Yellow)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.1, OnCastFinished=True)
- Consume (OnCastFinished=True)
- RandomMushroomEffect (mushroomTypeIndex=1, useDebugEffect=False, debugEffect=9, fartForce=1000.0, OnConsumed=True)
- ModifyStatus (statusType=Spores, changeAmount=0.05, ifSkeleton=False, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## LOC: NAME_SKULL
- use 1.0s, mass 5 (prefab Skull)
- parts: ItemParticles, ItemPhysicsSyncer, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX

## PARASOL
- use 0.2s, mass 5 (prefab Parasol_Roots Variant)
- Parasol (OnCastFinished=True)
- parts: Parasol, ItemImpactSFX, ItemUseFeedback, LootData, PhotonCleanupHelper

## SNOWBALL
- mass 5 (prefab Snowball)
- PlayAnimation (animationName=PlayerEat)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemScaleSyncer, Snowball, Bonkable, ItemCooking, Breakable

## FANNY PACK
- mass 50 (prefab Fannypack)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Backpack, ItemBackpackVisuals, CenterOfMass, BackPackAudio, BackpackStabilizer

## RESCUE CLAW
- use 0.2s, mass 5 (prefab RescueHook_Infinite)
- ReduceUses (consumeOnFullyUsed=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemCooking, ItemImpactSFX, RescueHook, RescueHookSFX

## JETPACK
- mass 50 (prefab Jetpack)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Backpack, ItemBackpackVisuals, CenterOfMass, BackPackAudio, BackpackStabilizer, JetpackItem, ItemImpactSFX

## ROCKETPACK
- use 1.0s, mass 50 (prefab Rocketpack)
- LightRocketPack (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Backpack, ItemBackpackVisuals, BackPackAudio, Rocketpack, BackpackStabilizer

## SCOUT'S INITIATIVE
- use 0.5s, mass 5 (prefab Amulet_SuperJump)
- StrangeGem (OnCastFinished=True)
- SuperJumpAmulet (petrifyPerUse=0.075, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, AmuletBase, ItemCooking

## CANDLESTICK
- use 0.5s, mass 5 (prefab Candle)
- LightCandle (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, ItemCooking, Candle, GloomSafeZone

## FROG
- uses 100000000, mass 5 (prefab Frog)
- parts: MobItem, FrogTongue, MobItemPhysicsSyncer, ItemCooking, PhotonCleanupHelper

## RITUAL DAGGER
- use 1.0s, mass 5 (prefab RitualDagger)
- SacrificeFriend (OnCastFinished=True)
- PlayItemAnimation (animationName=Active, useRPC=True, useBool=True, OnSecondaryPressed=True, OnSecondaryCancelled=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, RitualDaggerFeedBehavior

## GLIDER
- mass 5 (prefab Glider)
- parts: ItemImpactSFX, ItemUseFeedback, LootData, Glider, ItemPhysicsSyncer, ItemParticles, PhotonCleanupHelper

## LOC: NAME_WARPSKETBALL
- use 1.0s, mass 5 (prefab Warpsketball)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, Basketball, Bonkable, ItemCooking, WarpOnThrow

## AUTO-PARACHUTE
- mass 5 (prefab Parachute)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ParachuteItem

## EGG
- use 1.2s, mass 5 (prefab EggRaven)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.075, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, CenterOfMass, ItemImpactSFX

## SMALL EGG
- use 1.2s, mass 1 (prefab NestEgg_Raven)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Breakable, ItemImpactSFX

## SCOUT'S AMBITION
- use 1.0s, mass 5 (prefab Amulet_InfiniteStamina)
- StrangeGem (OnCastFinished=True)
- ApplyAffliction (OnCastFinished=True)
- ModifyStatus (statusType=Petrify, changeAmount=0.3, ifSkeleton=False, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, AmuletBase, ItemCooking

## SCOUT'S GENEROSITY
- use 1.0s, mass 5 (prefab Amulet_Clone)
- StrangeGem (OnCastFinished=True)
- CloneSelectedItem (petrify=25, petrifyMystical=45, range=8.0, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, AmuletBase, ItemCooking

## WARP FUNGUS
- mass 5 (prefab WarpFungus)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, WarpOnThrow

## SCOUT’S TENACITY
- use 1.0s, mass 5 (prefab Amulet_Healing)
- StrangeGem (OnCastFinished=True)
- HealingGem (healingToPetrifyRatio=0.5, minPetrify=0.1, maxPetrify=0.3, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, AmuletBase, ItemCooking

## SCOUT’S HONOR
- use 3.0s, mass 5 (prefab ScoutsHonor)
- PlayAnimation (animationName=PlayerEat)
- StrangeGem (OnCastFinished=True)
- WarpToShadowRealm (segmentToWarpTo=Void, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, WarpCompassVFX

## THE EARLY WORM
- use 1.2s, mass 5 (prefab EarlyWorm)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.05, OnCastFinished=True)
- Consume (OnCastFinished=True)
- ModifyStatus (statusType=Drowsy, changeAmount=-1.0, ifSkeleton=False, OnCastFinished=True)
- ThrowAchievement (achievementType=WellRestedBadge, OnConsumed=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, ItemUseFeedback, ItemImpactSFX, EarlyWorm, BackpackStabilizer, ItemCooking, PhotonCleanupHelper

## FROG LEGS
- use 1.2s, mass 5 (prefab FrogLegs)
- PlayAnimation (animationName=PlayerEat)
- RestoreHunger (restorationAmount=0.5, OnCastFinished=True)
- Consume (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemUseFeedback, ItemImpactSFX, ItemCooking

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_4_Poison)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_5_Zombies)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_7_BurningSun)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_8_Magma)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## TORN PAGE
- use 0.2s, mass 5 (prefab GuidebookPage_9_Gloom)
- Guidebook (OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Guidebook

## SCOUTMASTER'S SOUL
- use 2.0s, mass 5 (prefab ScoutmasterSoul)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, Breakable

## ANTI-ZOOKA
- uses 3, use 0.8s, mass 5 (prefab AntiZooka)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- RaycastSpawnSomething (maxDistance=25.0, backOffFromHitDistance=2.0, setShootableBasedOnRaycast=True, queryTriggerInteraction=Collide, OnCastFinished=True)
- Antizooka (shakeAmount=30.0, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemCooking, ItemImpactSFX, Antigrav

## WARP COMPASS
- uses 1, use 3.0s, mass 5 (prefab Cheat Compass 1)
- PlayAnimation (animationName=)
- ReduceUses (consumeOnFullyUsed=True, OnCastFinished=True)
- WarpToBiome (segmentToWarpTo=TheKiln, OnCastFinished=True)
- parts: ItemParticles, ItemPhysicsSyncer, LootData, ItemOptimizer, PhotonCleanupHelper, ItemImpactSFX, WarpCompassVFX
