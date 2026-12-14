using System;
using System.IO;
using FranMod.Content.Items;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

public sealed class ShiFuFlight : ModProjectile
{
    public override string Texture => FranShiFuVisuals.TexturePath;
    private Player Owner => Main.player[Projectile.owner];
    private bool Control => Main.myPlayer == Projectile.owner && !Main.dedServ;
    private FlightMotion motion;
    private BladePose pose;
    private Vector2 hand;
    private float frame, previous;
    private int age, duration, serial;
    private bool rightWasDown, leftWasDown, followThrough, returnRequested, struck, launched, skyStruck;
    private Vector2 lastAim;
    private readonly BladePose[] sweep = new BladePose[33];
    private int samples;
    private Vector2 sweepMin, sweepMax;
    private float sweepWidth;
    private BladePose landing;
    private int panelDamage;
    private int throwTicks;
    private FlightBeat NextSlash => Owner.GetModPlayer<FranStarPlayer>().NextSlashIsLift
        ? FlightBeat.Lift : FlightBeat.Cut;
    private const float ArrivalFrame = 11f;
    private bool Arriving => Beat == FlightBeat.Cast && previous < ArrivalFrame && frame >= ArrivalFrame;
    internal FlightBeat Beat => motion.Beat;
    internal BladePose CurrentPose => pose;
    internal int Duration => duration;
    internal FlightMotion Motion => motion;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
        Projectile.netImportant = true;
    }

    public override bool ShouldUpdatePosition() => false;

    internal void iHateAI_Start(bool cast, Vector2 aim)
    {
        leftWasDown = !Main.dedServ && PlayerInput.Triggers.Current.MouseLeft;
        rightWasDown = cast;
        iHateAI_Next(cast ? FlightBeat.Cast : NextSlash, Owner.MountedCenter, aim);
    }

    private void iHateAI_Next(FlightBeat beat, Vector2 from, Vector2 aim)
    {
        Player p = Owner;
        FranPlayer fran = p.GetModPlayer<FranPlayer>();
        bool charged = fran.Empowered;
        bool cast = beat == FlightBeat.Cast;
        if (!float.IsFinite(aim.X) || !float.IsFinite(aim.Y))
            aim = p.MountedCenter + Vector2.UnitX * p.direction * 140;
        Vector2 offset = aim - p.MountedCenter;
        Vector2 axis = offset.SafeNormalize(Vector2.UnitX * p.direction);
        int facing = Math.Abs(axis.X) < .045f ? p.direction : Math.Sign(axis.X);
        int element = FlightMotion.ElementStage;
        // 刀还是那把刀，形态变化只管多扫一截。
        bool extended = (beat is FlightBeat.Lift or FlightBeat.Impact) && FranStarWorld.iHateAI_Has(FranStarId.FormChange);
        float reach = extended ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.FormChangeReach), FranBalance.FormChangeReach) : 1f;
        float radius = FranShiFuVisuals.BladeLengthFromGripPixels * FranShiFuVisuals.TextureScale
            * 1.12f * FranBalance.iHateAI_GetFloat(nameof(FranBalance.BladeScale), FranBalance.BladeScale)
            * (charged ? (FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening) ? 1.35f : 1.3f) : 1f) * (element > 0 ? 1.09f : 1f);
        Vector2 target = p.MountedCenter;
        if (cast)
        {
            target += axis * Math.Clamp(offset.Length(), radius * .36f, FlightMotion.CastRange);
            // Мышь под носом? Всё равно кидаем вперёд.
            if (Vector2.Dot(target - from, axis) < radius * .65f)
                from = target - axis * radius * .77f;
            axis = (target - from).SafeNormalize(axis);
            followThrough = returnRequested = false;
        }
        else if (beat == FlightBeat.Recall)
        {
            axis = (from - target).SafeNormalize(axis);
            facing = motion.Facing;
            radius = motion.Radius;
        }
        else if (beat == FlightBeat.Rest)
        {
            axis = pose.Edge.SafeNormalize(motion.Axis);
            facing = motion.Facing;
            radius = pose.Edge.Length();
        }
        bool orbit = beat is FlightBeat.Cut or FlightBeat.Lift;
        float height = orbit ? Main.rand.NextFloat(.70f, .98f) : 1f;
        float skew = orbit ? Main.rand.NextFloat(-.18f, .18f) : 0f;
        motion = new(beat, from, target, axis, facing, radius, element, charged, reach, height, skew);
        if (cast) landing = motion.iHateAI_Pose(ArrivalFrame, default);
        int ticks = beat == FlightBeat.Recall ? throwTicks :
            CombinedHooks.TotalAnimationTime(p.HeldItem.useAnimation, p, p.HeldItem);
        if (charged && beat != FlightBeat.Recall) ticks = (int)(ticks / 1.35f);
        if (cast) ticks = throwTicks = FlightMotion.iHateAI_ThrowDuration(ticks, ref p.GetModPlayer<FranStarPlayer>().ThrowTickRemainder);
        duration = FlightMotion.iHateAI_DurationForUse(beat, ticks);
        serial++;
        age = 0;
        frame = -1;
        struck = launched = skyStruck = false;
        Array.Clear(Projectile.localNPCImmunity);
        float weight = FlightMotion.iHateAI_Weight(beat) +
            (extended ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.FormChangeBonus), FranBalance.FormChangeBonus) : 0f);
        panelDamage = p.GetWeaponDamage(p.HeldItem);
        Projectile.damage = FranStarBudget.iHateAI_Scale(panelDamage, weight);
        Projectile.CritChance = p.GetWeaponCrit(p.HeldItem);
        Projectile.knockBack = p.GetWeaponKnockback(p.HeldItem, p.HeldItem.knockBack) * (motion.Heavy ? 1.18f : .54f);
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(serial); w.Write((byte)motion.Beat); w.Write((byte)age); w.Write((byte)duration);
        w.WriteVector2(motion.From); w.WriteVector2(motion.Target); w.WriteVector2(motion.Axis);
        w.Write((sbyte)motion.Facing); w.Write(motion.Radius); w.Write((byte)motion.Element); w.Write(motion.Charged); w.Write(motion.Reach);
        w.Write(motion.Height); w.Write(motion.Skew);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        int sequence = r.ReadInt32();
        FlightBeat beat = (FlightBeat)r.ReadByte();
        int elapsed = r.ReadByte(), ticks = r.ReadByte();
        Vector2 from = r.ReadVector2(), mubiao = r.ReadVector2(), zhou = r.ReadVector2();
        int facing = r.ReadSByte();
        float banjing = r.ReadSingle();
        int element = r.ReadByte(); bool charged = r.ReadBoolean(); float gou = r.ReadSingle();
        float gao = r.ReadSingle(), skew = r.ReadSingle();
        if (!float.IsFinite(gao + skew) || gao is < .69f or > 1f || Math.Abs(skew) > .19f) return;
        int minDuration = beat switch { FlightBeat.Cast => 4, FlightBeat.Recall => 2, _ => 6 };
        if (!float.IsFinite(gou) || gou is < .1f or > 4f || sequence < serial || beat > FlightBeat.Rest || ticks < minDuration || ticks > 60 || elapsed > ticks ||
            facing is not (1 or -1) || banjing is < 24 or > 420 || !float.IsFinite(banjing) ||
            !float.IsFinite(from.LengthSquared() + mubiao.LengthSquared() + zhou.LengthSquared()) ||
            zhou.LengthSquared() is < .95f or > 1.05f || element > 3)
            return;
        if (sequence == serial && duration > 0) return;
        Projectile.timeLeft = 90;
        serial = sequence;
        duration = ticks;
        age = Math.Max(0, elapsed - 1);
        motion = new(beat, from, mubiao, zhou, facing, banjing, element, charged, gou, gao, skew);
        if (beat == FlightBeat.Cast) landing = motion.iHateAI_Pose(ArrivalFrame, default);
        frame = -1;
        struck = launched = skyStruck = false;
        Array.Clear(Projectile.localNPCImmunity);
    }

    public override void AI()
    {
        Player p = Owner;
        if (!p.active || p.dead || p.HeldItem.ModItem is not ShiFu || p.CCed || p.noItems)
        { Projectile.Kill(); return; }
        if (duration == 0) return;
        if (Control)
        {
            bool input = !p.mouseInterface && !Main.playerInventory && !Main.mapFullscreen && !Main.inFancyUI;
            bool left = input && PlayerInput.Triggers.Current.MouseLeft;
            bool right = input && PlayerInput.Triggers.Current.MouseRight;
            iHateAI_AdvanceInput(left, right, Main.MouseWorld);
            if (!Projectile.active) return;
            Projectile.timeLeft = 60;
        }
        else if (age >= duration && !motion.Held)
        {
            samples = 0;
            return;
        }

        // 下一拍的包还在路上，先把刀拴手上，别让它悬空摸鱼。
        bool waiting = age >= duration;
        p.heldProj = Projectile.whoAmI;
        p.itemTime = p.itemAnimation = 2;
        p.ChangeDir(motion.Facing);
        previous = frame;
        frame = motion.iHateAI_FrameAt(Math.Min(age, duration - 1), duration);
        if (previous < 0) previous = frame;
        Vector2 oldHand = hand;
        // Out we go on rails. Coming home? Find the hand first.
        Vector2 arm = motion.Axis;
        if (motion.Held) arm = motion.iHateAI_HeldEdge(frame);
        else if (Beat == FlightBeat.Cast)
        {
            pose = motion.iHateAI_Pose(frame, p.MountedCenter);
            arm = (pose.Center - p.MountedCenter).SafeNormalize(motion.Axis);
        }
        float jiao = arm.ToRotation();
        float zhuan = jiao - MathHelper.PiOver2;
        var stretch = frame < 2f && Beat != FlightBeat.Rest ? Player.CompositeArmStretchAmount.ThreeQuarters :
            Player.CompositeArmStretchAmount.Full;
        p.itemRotation = MathHelper.WrapAngle(jiao + (p.direction < 0 ? MathHelper.Pi : 0));
        p.SetCompositeArmFront(true, stretch, zhuan);
        hand = p.GetFrontHandPosition(stretch, zhuan) + new Vector2(0, p.gfxOffY);
        if (motion.Held) pose = new(hand, hand + arm);
        else if (Beat == FlightBeat.Recall) pose = motion.iHateAI_Pose(frame, hand);
        Projectile.Center = pose.Center;
        Projectile.rotation = pose.Edge.ToRotation();
        if (motion.Heavy || Beat == FlightBeat.Cast)
            p.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter,
                zhuan - .54f * motion.Facing);
        if (waiting) { samples = 0; return; }
        iHateAI_PrepareSweep(oldHand);
        if (Control) iHateAI_EmitAttackEffects(p);
        iHateAI_UpdateTelekinesis();
        // 觉醒·黑雷：每一拍（挥砍到命中帧 / 投掷出手）劈一次天雷，由所有者生成，正常同步。
        if (Control && !skyStruck && Beat != FlightBeat.Rest &&
            frame >= (motion.Slash ? motion.HitFrame : Beat == FlightBeat.Cast ? 10f : 2f))
        {
            skyStruck = true;
            p.GetModPlayer<FranStarPlayer>().iHateAI_OnAwakeningSwing(Projectile, motion.Slash ? motion.iHateAI_StrikePoint(hand) : pose.Center, motion.Axis);
        }
        if (!Main.dedServ)
        {
            Lighting.AddLight(pose.Center, FlyingBladeRenderer.iHateAI_Tint(motion).ToVector3() * .48f);
            iHateAI_PlayBeat();
        }
        age++;
    }

    // 攻速一高直接跳过第 11 帧。跨过去也算，只有本人发弹。
    internal void iHateAI_EmitAttackEffects(Player p)
    {
        if (motion.Slash && previous < motion.HitFrame && frame >= motion.HitFrame)
        {
            var skills = p.GetModPlayer<FranStarPlayer>();
            // 砍空气也算一刀！点按也算。收刀那下另算。
            if (Beat is FlightBeat.Cut or FlightBeat.Lift)
                skills.NextSlashIsLift = Beat == FlightBeat.Cut;
            if (Beat == FlightBeat.Lift && FranStarWorld.iHateAI_Has(FranStarId.KineticBurst))
                iHateAI_SpawnEdge(hand + motion.Axis * motion.Radius * .38f, motion.Axis * FlightEdge.WaveSpeed,
                    FranBalance.iHateAI_GetFloat(nameof(FranBalance.FinisherWaveWeight), FranBalance.FinisherWaveWeight), EdgeKind.Wave);
            if (motion.Heavy) skills.iHateAI_OnImpactHitFrame(Projectile, motion.Axis, Projectile.damage);
        }
        if (!Arriving || !FranStarWorld.iHateAI_Has(FranStarId.KineticBurst)) return;
        // Кубики бросает хозяин. Остальным уже прилетает скорость.
        const int count = 3;
        float meteorDamage = FranBalance.iHateAI_GetFloat(nameof(FranBalance.MeteorWeight), FranBalance.MeteorWeight);
        Span<Vector2> launches = stackalloc Vector2[count];
        iHateAI_RollMeteorLaunches(launches);
        for (int i = 0; i < count; i++)
            iHateAI_SpawnEdge(motion.Target, launches[i], meteorDamage, EdgeKind.Meteor, i);
        float weight = FranBalance.iHateAI_GetFloat(nameof(FranBalance.DetonationWeight), FranBalance.DetonationWeight);
        float radius = motion.Radius * FranBalance.iHateAI_GetFloat(nameof(FranBalance.DetonationRadius), FranBalance.DetonationRadius);
        int slot = Projectile.NewProjectile(Projectile.GetSource_FromThis(), motion.Target, Vector2.Zero,
            ModContent.ProjectileType<FranKineticBurst>(), FranStarBudget.iHateAI_Scale(panelDamage, weight),
            Projectile.knockBack * .6f, Projectile.owner, radius, motion.Axis.ToRotation(), motion.Charged ? 1f : 0f);
        if (Main.projectile.IndexInRange(slot)) Main.projectile[slot].CritChance = Projectile.CritChance;
    }

    internal void iHateAI_AdvanceInput(bool left, bool right, Vector2 aim)
    {
        bool pressLeft = left && !leftWasDown, pressRight = right && !rightWasDown;
        leftWasDown = left;
        rightWasDown = right;
        if (right || left) lastAim = aim;
        if (Beat == FlightBeat.Rest && (left || right))
        {
            iHateAI_Next(right ? FlightBeat.Cast : NextSlash, pose.Grip, aim);
            return;
        }
        if (motion.Slash && pressRight)
        {
            iHateAI_Next(FlightBeat.Cast, frame < 0 ? motion.From : pose.Grip, aim);
            return;
        }
        if (Beat is FlightBeat.Cast or FlightBeat.Recall)
        {
            if (pressLeft || left && !right)
            {
                followThrough = true;
                if (Beat == FlightBeat.Cast) returnRequested = true;
            }
            if (Beat == FlightBeat.Cast && returnRequested && frame >= ArrivalFrame)
            {
                // Before the flip the tip, not the hilt, is on the far side of the target.
                // Anchor the reversed blade there so a quick recall cannot skip the return hit.
                Vector2 far = frame <= 12.5f ? pose.Tip :
                    frame < 16f ? motion.Target + motion.Axis * motion.Radius * .46f : pose.Grip;
                iHateAI_Next(FlightBeat.Recall, far, aim);
                return;
            }
        }
        if (age < duration) return;
        if (Beat == FlightBeat.Rest || Beat == FlightBeat.Recall && !followThrough && !left && !right)
        { Projectile.Kill(); return; }
        FlightBeat xia = Beat switch
        {
            FlightBeat.Cast => FlightBeat.Recall,
            FlightBeat.Recall when followThrough || left && !right => FlightBeat.Impact,
            _ when right => FlightBeat.Cast,
            _ when !left => FlightBeat.Rest,
            FlightBeat.Cut => FlightBeat.Lift,
            FlightBeat.Lift => FlightBeat.Cut,
            _ => NextSlash
        };
        iHateAI_Next(xia, pose.Grip, left || right ? aim : lastAim);
    }

    // 念动（骷髅王）：投掷/回收期间每 3 帧把附近非 Boss 敌人轻拉向刀身。
    private void iHateAI_UpdateTelekinesis() {
        if (!FranStarWorld.iHateAI_Has(FranStarId.Telekinesis) || Beat is not (FlightBeat.Cast or FlightBeat.Recall)) return;
        if (Main.netMode != NetmodeID.MultiplayerClient && age % 3 == 0)
        {
            for (int i = 0; i < Main.maxNPCs; i++) {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.boss || npc.dontTakeDamage || npc.knockBackResist <= 0f) continue;
                Vector2 to = pose.Center - npc.Center;
                float juli = to.Length();
                if (juli < 24f || juli > 220f) continue;
                npc.velocity = Vector2.Lerp(npc.velocity, to / juli * 6f * npc.knockBackResist, .22f);
                npc.netUpdate = true;
            }
        }
    }

    internal static void iHateAI_RollMeteorLaunches(Span<Vector2> launches)
    {
        // 隔开 18 度再洗牌。挤在一起还以为只掉了一颗。
        int shu = launches.Length;
        Span<float> angles = stackalloc float[shu];
        float free = 140f - 18f * (shu - 1);
        for (int i = 0; i < shu; i++) angles[i] = Main.rand.NextFloat(free);
        angles.Sort();
        for (int i = 0; i < shu; i++)
            angles[i] = MathHelper.ToRadians(-160f + angles[i] + 18f * i);
        for (int i = 0; i < shu; i++) {
            int j = Main.rand.Next(i, shu);
            (angles[i], angles[j]) = (angles[j], angles[i]);
            int lane = (i + 1) / 2;
            float previousDistance = new Vector2(lane * 174f, 580f - lane * 65f).Length();
            float juli = previousDistance * Main.rand.NextFloat(.5f, 1f);
            launches[i] = angles[i].ToRotationVector2() * (juli / FlightEdge.RiseTicks);
        }
    }

    private void iHateAI_SpawnEdge(Vector2 center, Vector2 velocity, float weight, EdgeKind kind, int order = 0) {
        int shang = FranStarBudget.iHateAI_Scale(panelDamage, weight);
        float daxiao = kind == EdgeKind.Meteor ? .19f : .62f;
        int hao = Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, velocity,
            ModContent.ProjectileType<FlightEdge>(), shang, Projectile.knockBack * .25f, Projectile.owner,
            motion.Element, motion.Radius * daxiao, (order << 3) | ((int)kind << 1) | (motion.Charged ? 1 : 0));
        if (Main.projectile.IndexInRange(hao))
        {
            Main.projectile[hao].CritChance = Projectile.CritChance;
            // Owner spawns it. Grab the damage now, before somebody whips out a pickaxe.
            if (Main.projectile[hao].ModProjectile is FlightEdge edge)
                edge.PanelDamage = panelDamage;
        }
    }

    private void iHateAI_PrepareSweep(Vector2 oldHand)
    {
        samples = 0;
        if (Beat == FlightBeat.Rest) return;
        float qi = motion.Slash ? motion.HitFrame - (Beat == FlightBeat.Impact ? 2f : 2.5f) : Beat == FlightBeat.Cast ? 4 : 0;
        float end = motion.Slash ? motion.HitFrame + (motion.Heavy ? 5f : 3f) : Beat == FlightBeat.Cast ? 14 : 7;
        if (previous > end || frame < qi) return;
        float a = Math.Max(previous, qi), b = Math.Min(frame, end);
        int bu1 = Math.Clamp((int)MathF.Ceiling((b - a) * 10), 1, sweep.Length - 1);
        bool interpolate = motion.Slash && frame > previous && Vector2.DistanceSquared(oldHand, hand) < 96f * 96f;
        sweepWidth = Math.Clamp(motion.Radius * (motion.Heavy ? .26f : .19f), 22, 74);
        sweepMin = new Vector2(float.MaxValue);
        sweepMax = new Vector2(float.MinValue);
        for (int i = 0; i <= bu1; i++) {
            float t1 = MathHelper.Lerp(a, b, i / (float)bu1);
            Vector2 grip = interpolate ? Vector2.Lerp(oldHand, hand, (t1 - previous) / (frame - previous)) : hand;
            BladePose s = motion.iHateAI_Pose(t1, grip);
            Vector2 tip = s.Grip + s.Edge * motion.Reach * (motion.Element > 0 ? 1.13f : 1.04f);
            sweep[samples++] = new(s.Grip, tip);
            sweepMin = Vector2.Min(sweepMin, Vector2.Min(s.Grip, tip));
            sweepMax = Vector2.Max(sweepMax, Vector2.Max(s.Grip, tip));
        }
        sweepMin -= new Vector2(sweepWidth);
        sweepMax += new Vector2(sweepWidth);
    }

    // Reserve enemies on the landing blade until arrival. An early, weak hit must not
    // consume their once-per-beat local immunity, even on a fast or very short cast.
    internal bool iHateAI_AtDestination(Rectangle box)
    {
        float dian = 0;
        return box.Contains(motion.Target.ToPoint()) || Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(),
            landing.Grip, landing.Tip, sweepWidth, ref dian);
    }

    public override bool? CanDamage() => samples > 0 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (samples == 0) return false;
        if (Beat == FlightBeat.Cast && iHateAI_AtDestination(targetHitbox)) return Arriving;
        if (targetHitbox.Right < sweepMin.X || targetHitbox.Left > sweepMax.X ||
            targetHitbox.Bottom < sweepMin.Y || targetHitbox.Top > sweepMax.Y) return false;
        for (int i = 0; i < samples; i++) {
            float dian = 0;
            BladePose s = sweep[i];
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), s.Grip,
                s.Tip, sweepWidth, ref dian)) return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (FranBalance.iHateAI_IsWormBossSegment(target))
            modifiers.FinalDamage *= FranBalance.SwingWormBossDamageMultiplier;
        if (Beat == FlightBeat.Cast)
        {
            if (!iHateAI_AtDestination(target.Hitbox))
            {
                modifiers.SourceDamage *= FranBalance.iHateAI_GetFloat(nameof(FranBalance.OutboundPathWeight), FranBalance.OutboundPathWeight);
                return;
            }
            modifiers.SourceDamage *= FranBalance.iHateAI_GetDiscDamageMultiplier();
        }
        if (Beat == FlightBeat.Cast || motion.Slash && target.Hitbox.Distance(Owner.Center) < motion.Radius * 1.6f)
            modifiers.FinalDamage *= FranBalance.iHateAI_GetFloat(nameof(FranBalance.DirectStrikeBonus), FranBalance.DirectStrikeBonus);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (motion.Element == 2) target.AddBuff(BuffID.OnFire3, 120);
        if (struck) return;
        struck = true;
        Vector2 contact = target.Hitbox.ClosestPointInRect(pose.Center);
        if (Control)
            Owner.GetModPlayer<FranStarPlayer>().iHateAI_OnFlightStrike(Projectile, target, contact, motion.Heavy);
        Vector2 fang = motion.Slash ? motion.Axis.RotatedBy((Beat == FlightBeat.Lift ? -1 : 1) *
            motion.Facing * (motion.Heavy ? .26f : .82f)) : pose.Edge.SafeNormalize(motion.Axis);
        if (!Main.dedServ)
        {
            bool thunder = motion.Slash && (motion.Element == 3 || motion.Heavy && FranStarWorld.iHateAI_Has(FranStarId.Thunder));
            var effect = !thunder ? ImpactThunder.None : motion.Heavy ? ImpactThunder.Heavy : ImpactThunder.Blade;
            FlightEffects.iHateAI_Burst(contact, fang, motion.Heavy ? 1.2f : .73f, motion.Element, motion.Charged, effect);
            SoundEngine.PlaySound(motion.Heavy ? FlightSounds.Slam : FlightSounds.Hit, contact);
            if (motion.Heavy)
                Owner.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(contact, (motion.Charged ? 5.5f : 3.2f) +
                    (FranStarWorld.iHateAI_Has(FranStarId.FormChange) ? 1.5f : 0f));
        }
    }

    private void iHateAI_PlayBeat() {
        float fang = motion.Slash ? motion.HitFrame - 2 : Beat == FlightBeat.Cast ? 6 : 0;
        if (launched || frame < fang || Beat == FlightBeat.Rest) return;
        launched = true;
        SoundEngine.PlaySound(FlightSounds.iHateAI_For(Beat), pose.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (duration > 0 && frame >= 0)
            FlyingBladeRenderer.iHateAI_Draw(motion, pose, frame, hand, FranShiFuVisuals.Texture, FranShiFuVisuals.GlowTexture);
        return false;
    }
}
