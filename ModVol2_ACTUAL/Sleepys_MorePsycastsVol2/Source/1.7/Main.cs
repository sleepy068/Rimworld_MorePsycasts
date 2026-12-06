using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.Sound;
using Verse.AI.Group;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using System.Reflection;


namespace Sleepys_MorePsycastsVol2
{

    //Comp Properties
    public class CompProperties_SLP_AbilityGaspop : CompProperties_AbilityEffect
    {
        public float smokeRadius;

        public CompProperties_SLP_AbilityGaspop() => this.compClass = typeof(CompAbilityEffect_SLP_Gaspop);
    }

    public class CompProperties_SLP_AbilityFoamskip : CompProperties_AbilityEffect
    {
        public CompProperties_SLP_AbilityFoamskip()
        {
            this.compClass = typeof(CompAbilityEffect_SLP_Foamskip);
        }
    }

	public class CompProperties_SLP_AbilityGiveAnotherHediff : CompProperties_AbilityEffectWithDuration
	{
		public HediffDef hediffDef;
		public bool onlyBrain;
		public bool applyToSelf;
		public bool onlyApplyToSelf;
		public bool applyToTarget = true;
		public bool replaceExisting;
		public float severity = -1f;
		public bool ignoreSelf;
	}

	public class CompProperties_SLP_PurifyFood : CompProperties_AbilityEffect
	{
		public float rangeRadius;
		public float rotRedunctionPercFactor = 0.8f;

		public CompProperties_SLP_PurifyFood() => this.compClass = typeof(CompAbilityEffect_SLP_Gaspop);
	}

	public class CompProperties_SLP_PlantGrowth : CompProperties_AbilityEffect
	{
		public float rangeRadius;
		public float plantGrowthAmount = 0.33f;
		public float plantGrowthMax = 0.80f;

		public CompProperties_SLP_PlantGrowth() => this.compClass = typeof(CompAbilityEffect_SLP_PlantGrowth);
	}

	public class CompProperties_SLP_MetSwarm : CompProperties_AbilityEffect
	{
		public int NumOfMeteorLow = 3;
		public int NumOfMeteorMid = 5;
		public int NumOfMeteorHigh = 7;
		public int resourceChance = 2;
		public float drawRange = 15.9f;

		public CompProperties_SLP_MetSwarm() => this.compClass = typeof(CompAbilityEffect_SLP_MetSwarm);
	}

	//Comp Ability Effect
	public class CompAbilityEffect_SLP_Gaspop : CompAbilityEffect
    {
        public CompProperties_SLP_AbilityGaspop Props => (CompProperties_SLP_AbilityGaspop)this.props;

		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			GenExplosion.DoExplosion(target.Cell, parent.pawn.MapHeld, Props.smokeRadius, DamageDefOf.ToxGas, null, -1, -1f, null, null, null, null, null, 0f, 1, GasType.ToxGas);
		}

		public override void DrawEffectPreview(LocalTargetInfo target)
        {
            GenDraw.DrawRadiusRing(target.Cell, this.Props.smokeRadius);
        }

    }

	public class CompAbilityEffect_SLP_Foamskip : CompAbilityEffect
	{
		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			Map map = parent.pawn.Map;
			foreach (IntVec3 item in AffectedCells(target, map))
			{
				if (!item.InBounds(map))
				{
					continue;
				}
				List<Thing> thingList = item.GetThingList(map);
				for (int num = thingList.Count - 1; num >= 0; num--)
				{
					if (thingList[num] is Fire)
					{
						thingList[num].Destroy();
					}
					else if (thingList[num] is Pawn pawn)
					{
						pawn.GetInvisibilityComp()?.DisruptInvisibility();
					}
				}
				if (!item.Filled(map))
				{
					FilthMaker.TryMakeFilth(item, map, ThingDefOf.Filth_FireFoam);
				}
				FleckCreationData dataStatic = FleckMaker.GetDataStatic(item.ToVector3Shifted(), map, FleckDefOf.Smoke);
				dataStatic.rotationRate = Rand.Range(-30, 30);
				dataStatic.rotation = 90 * Rand.RangeInclusive(0, 3);
				map.flecks.CreateFleck(dataStatic);
				CompAbilityEffect_Teleport.SendSkipUsedSignal(item, parent.pawn);
			}
		}

		private IEnumerable<IntVec3> AffectedCells(LocalTargetInfo target, Map map)
		{
			if (!target.Cell.InBounds(map) || target.Cell.Filled(parent.pawn.Map))
			{
				yield break;
			}
			foreach (IntVec3 item in GenRadial.RadialCellsAround(target.Cell, parent.def.EffectRadius, useCenter: true))
			{
				if (item.InBounds(map) && GenSight.LineOfSightToEdges(target.Cell, item, map, skipFirstCell: true))
				{
					yield return item;
				}
			}
		}

		public override void DrawEffectPreview(LocalTargetInfo target)
		{
			GenDraw.DrawFieldEdges(this.AffectedCells(target, this.parent.pawn.Map).ToList<IntVec3>(), this.Valid(target, false) ? Color.white : Color.red);
		}

		public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
		{
			if (target.Cell.Filled(parent.pawn.Map))
			{
				if (throwMessages)
				{
					Messages.Message("AbilityOccupiedCells".Translate(parent.def.LabelCap), target.ToTargetInfo(parent.pawn.Map), MessageTypeDefOf.RejectInput, historical: false);
				}
				return false;
			}
			return true;
		}
	}

	public class CompAbilityEffect_SLP_GiveAnotherHediff : CompAbilityEffect_WithDuration
	{
		public CompProperties_SLP_AbilityGiveAnotherHediff Props => (CompProperties_SLP_AbilityGiveAnotherHediff)this.props;

		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			if (this.Props.ignoreSelf && target.Pawn == this.parent.pawn)
				return;
			if (!this.Props.onlyApplyToSelf && this.Props.applyToTarget)
				this.ApplyInner(target.Pawn, this.parent.pawn);
			if (!this.Props.applyToSelf && !this.Props.onlyApplyToSelf)
				return;
			this.ApplyInner(this.parent.pawn, target.Pawn);
		}

		protected void ApplyInner(Pawn target, Pawn other)
		{
			if (target == null)
				return;
			if (this.TryResist(target))
			{
				MoteMaker.ThrowText(target.DrawPos, target.Map, (string)"Resisted".Translate());
			}
			else
			{
				if (this.Props.replaceExisting)
				{
					Hediff firstHediffOfDef = target.health.hediffSet.GetFirstHediffOfDef(this.Props.hediffDef);
					if (firstHediffOfDef != null)
						target.health.RemoveHediff(firstHediffOfDef);
				}
				Hediff hediff = HediffMaker.MakeHediff(this.Props.hediffDef, target, this.Props.onlyBrain ? target.health.hediffSet.GetBrain() : (BodyPartRecord)null);
				HediffComp_Disappears comp1 = hediff.TryGetComp<HediffComp_Disappears>();
				if (comp1 != null)
					comp1.ticksToDisappear = this.GetDurationSeconds(target).SecondsToTicks();
				if ((double)this.Props.severity >= 0.0)
					hediff.Severity = this.Props.severity;
				HediffComp_Link comp2 = hediff.TryGetComp<HediffComp_Link>();
				if (comp2 != null)
				{
					comp2.other = (Thing)other;
					comp2.drawConnection = target == this.parent.pawn;
				}
				target.health.AddHediff(hediff);
			}
		}

		protected virtual bool TryResist(Pawn pawn) => false;

		public override bool AICanTargetNow(LocalTargetInfo target)
		{
			return this.parent.pawn.Faction != Faction.OfPlayer && target.Pawn != null;
		}
	}

	public class CompAbilityEffect_SLP_PurifyFood : CompAbilityEffect
	{
		public CompProperties_SLP_PurifyFood Props => (CompProperties_SLP_PurifyFood)this.props;
		private static readonly FieldInfo poisonPct = typeof(CompFoodPoisonable).GetField("poisonPct", BindingFlags.Instance | BindingFlags.NonPublic);
		private static readonly FieldInfo rotProgressPct = typeof(CompRottable).GetField("rotProgressInt", BindingFlags.Instance | BindingFlags.NonPublic);

		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			Map map = parent.pawn.Map;
			float rotReduction;
			float checkNewRotAmount;
			float setNewRotAmount;

			foreach (IntVec3 cell in GenRadial.RadialCellsAround(target.Cell, this.Props.rangeRadius, true))
			{

				if (!cell.InBounds(map))
					continue;

				List<Thing> things = cell.GetThingList(map);

				// Remove Food Posion and Rot Progress
				foreach (Thing thing in things)
				{
					if (thing.def.IsNutritionGivingIngestible && !(thing is Plant))
					{
						CompFoodPoisonable comp = thing.TryGetComp<CompFoodPoisonable>();
						if (comp != null && poisonPct != null)
                        {
							poisonPct.SetValue(comp, 0f);
						}

						CompRottable comp2 = thing.TryGetComp<CompRottable>();
						if (comp2 != null && rotProgressPct != null)
                        {
							if (!(thing is Corpse corpse) || corpse.GetRotStage() == RotStage.Fresh)
							{
								CompRottable rotComp = thing.TryGetComp<CompRottable>();
								float currentRot = (float)rotProgressPct.GetValue(rotComp);
								rotReduction = currentRot * this.Props.rotRedunctionPercFactor;
								checkNewRotAmount = currentRot - rotReduction;
								if (checkNewRotAmount < 0)
								{
									setNewRotAmount = 0f;
								}
								else
								{
									setNewRotAmount = checkNewRotAmount;
								}
								rotProgressPct.SetValue(comp2, setNewRotAmount);
							}
						}

						SLP_Utilities_V2.SpawnFleck(new LocalTargetInfo(cell), FleckDefOf.PsycastSkipInnerExit, map);
						SLP_Utilities_V2.SpawnFleck(new LocalTargetInfo(cell), FleckDefOf.PsycastSkipOuterRingExit, map);
						SLP_Utilities_V2.SpawnEffecter(new LocalTargetInfo(cell), EffecterDefOf.Skip_Exit, map, 60, this.parent);
					}
				}
			}
		}

		public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, this.Props.rangeRadius);

	}

	public class CompAbilityEffect_SLP_PlantGrowth : CompAbilityEffect
	{
		public CompProperties_SLP_PlantGrowth Props => (CompProperties_SLP_PlantGrowth)this.props;
		
		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			Map map = parent.pawn.Map;

			foreach (IntVec3 cell in GenRadial.RadialCellsAround(target.Cell, this.Props.rangeRadius, true))
			{

				if (!cell.InBounds(map))
					continue;

				List<Thing> things = cell.GetThingList(map);

				foreach (Thing thing in things)
				{
					if (thing is Plant plant)
					{

						if (plant.LifeStage == PlantLifeStage.Sowing)
							continue;

						if (plant.Growth > this.Props.plantGrowthMax)
						{
							plant.Growth = plant.Growth;
						}
						else if (plant.Growth + this.Props.plantGrowthAmount > this.Props.plantGrowthMax)
						{
							plant.Growth = this.Props.plantGrowthMax;
						}
						else
						{
							plant.Growth += this.Props.plantGrowthAmount;
						}

						SLP_Utilities_V2.SpawnFleck(new LocalTargetInfo(cell), FleckDefOf.PsycastSkipInnerExit, map);
						SLP_Utilities_V2.SpawnFleck(new LocalTargetInfo(cell), FleckDefOf.PsycastSkipOuterRingExit, map);
						SLP_Utilities_V2.SpawnEffecter(new LocalTargetInfo(cell), EffecterDefOf.Skip_Exit, map, 60, this.parent);
					}
				}
			}
		}

		public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, this.Props.rangeRadius);

	}

	public class CompAbilityEffect_SLP_MetSwarm : CompAbilityEffect
	{
		public CompProperties_SLP_MetSwarm Props => (CompProperties_SLP_MetSwarm)this.props;

		public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
		{
			base.Apply(target, dest);
			int probabilityChunks = UnityEngine.Random.Range(0, 100);
			int numOfChunks;
			int spawnedChunks = 0;

			if (probabilityChunks <= 64)
			{
				numOfChunks = this.Props.NumOfMeteorLow;
			}
			else if (probabilityChunks > 64 && probabilityChunks <= 84)
			{
				numOfChunks = this.Props.NumOfMeteorMid;
			}
			else
			{
				numOfChunks = this.Props.NumOfMeteorHigh;
			}

			if (!Valid(target))
				return;

			while (spawnedChunks < numOfChunks)
            {
				SLP_SpawnMeteorite(target.Cell, this.parent.pawn.Map);
				spawnedChunks++;
			}

		}

		public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
		{
			if (!target.IsValid || !target.Cell.InBounds(this.parent.pawn.Map))
			{
				return false;
			}
			if (target.Cell.Roofed(this.parent.pawn.Map))
			{
				if (throwMessages)
					Messages.Message((string)("CannotUseAbility".Translate((NamedArgument)this.parent.def.label) + ": " + "AbilityRoofed".Translate()), (LookTargets)target.ToTargetInfo(this.parent.pawn.Map), MessageTypeDefOf.RejectInput, false);
				return false;
			}
			foreach (IntVec3 item in GenAdj.OccupiedRect(target.Cell, Rot4.North, new IntVec2(2, 2)))
			{

				if (!item.InBounds(this.parent.pawn.Map))
				{
					if (throwMessages)
						Messages.Message((string)("CannotUseAbility".Translate((NamedArgument)this.parent.def.label) + ": " + "AbilityNotEnoughFreeSpace".Translate()), (LookTargets)target.ToTargetInfo(this.parent.pawn.Map), MessageTypeDefOf.RejectInput, false);
					return false;
				}

				RoofDef roof = item.GetRoof(this.parent.pawn.Map);
				if (roof != null && roof.isThickRoof)
				{
					if (throwMessages)
						Messages.Message((string)("CannotUseAbility".Translate((NamedArgument)this.parent.def.label) + ": " + "AbilityNotEnoughFreeSpace".Translate()), (LookTargets)target.ToTargetInfo(this.parent.pawn.Map), MessageTypeDefOf.RejectInput, false);
					return false;
				}
			}
			return true;
		}

		private void SLP_SpawnMeteorite(IntVec3 firstChunkPos, Map map)
		{
			List<Thing> contents;
			bool allowResources = UnityEngine.Random.Range(0, 100) < this.Props.resourceChance;

			do
			{
				contents = ThingSetMakerDefOf.Meteorite.root.Generate();
				if (!allowResources)
				{
					contents.RemoveAll(thing => !thing.def.IsNonResourceNaturalRock);
				}
			}
			while (contents.Count == 0);

			IntVec3 pos = firstChunkPos + new IntVec3(UnityEngine.Random.Range(-10, 10), 0, UnityEngine.Random.Range(-10, 10));

			if (this.TryFindShipChunkDropCell(pos, map, 5, out pos))
				{
					if (!pos.Roofed(this.parent.pawn.Map) && pos.InBounds(this.parent.pawn.Map))
						this.SpawnMeteorite(pos, map, contents);
				}
		}

		private void SpawnMeteorite(IntVec3 pos, Map map, List<Thing> contents)
		{
			SkyfallerMaker.SpawnSkyfaller(ThingDefOf.MeteoriteIncoming, contents, pos, map);
		}


		private bool TryFindShipChunkDropCell(IntVec3 nearLoc, Map map, int maxDist, out IntVec3 pos)
		{
			return CellFinderLoose.TryFindSkyfallerCell(ThingDefOf.MeteoriteIncoming, map, TerrainAffordanceDefOf.Light, out pos, 10, nearLoc, maxDist, avoidColonistsIfExplosive: false, alwaysAvoidColonists: false);
		}

		public override void DrawEffectPreview(LocalTargetInfo target) => GenDraw.DrawRadiusRing(target.Cell, this.Props.drawRange);
	}

	public class SLP_Utilities_V2
	{
		
		public static void SpawnFleck(LocalTargetInfo target, FleckDef def, Map map)
		{
			if (target.HasThing)
				FleckMaker.AttachedOverlay(target.Thing, def, Vector3.zero);
			else
				FleckMaker.Static(target.Cell, map, def);
		}

		public static void SpawnEffecter(
		  LocalTargetInfo target,
		  EffecterDef def,
		  Map map,
		  int maintainForTicks,
		  Ability parent)
		{
			Effecter eff = !target.HasThing ? def.Spawn(target.Cell, map) : def.Spawn(target.Thing, map);
			parent.AddEffecterToMaintain(eff, target.Cell, maintainForTicks);
		}
	}

	[DefOf]
	public static class SLP_ChunksDefOf_V2
	{
		public static ThingDef ChunkSandstone;
		public static ThingDef ChunkGranite;
		public static ThingDef ChunkLimestone;
		public static ThingDef ChunkSlate;
		public static ThingDef ChunkMarble;
	}
}
