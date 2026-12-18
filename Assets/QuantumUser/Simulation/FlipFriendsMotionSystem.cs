namespace Quantum
{
    using Photon.Deterministic;

    public unsafe class FlipFriendsMotionSystem : SystemMainThread
    {
        private static readonly FP Tolerance = FP.FromRaw(16);
        public const int SwitchRecoveryTicks = 10;

        public override void Update(Frame frame)
        {
            Initialize(frame);
            if (frame.Global->FlipFriendsCompletedFrame > 0) return;
            if (frame.Global->FlipFriendsMotionStartedFrame == 0)
            {
                int count = 0; var players = frame.Filter<FlipFriendsPlayer>(); while (players.Next(out _, out _)) count++;
                if (count < frame.MaxPlayerCount) return;
                frame.Global->FlipFriendsMotionStartedFrame = frame.Number;
                var motions = frame.Filter<FlipFriendsMotion>();
                while (motions.NextUnsafe(out _, out var state)) state->ReadyFrame = frame.Number + 12;
            }
            Buttons(frame);
            SampleSwitches(frame);
            ToggleTerrain(frame);
            FlipFriendsConveyorSystem.Update(frame);
            var configs = frame.RuntimeConfig.Motions;
            if (configs == null) return;
            // 콘텐츠 ID 순으로 생성한 엔티티 순서를 유지한다. 모든 승객의 가능 여부를 먼저 조사한 뒤 한 번에 이동한다.
            var query = frame.Filter<FlipFriendsMotion>();
            while (query.NextUnsafe(out _, out var state))
            {
                if (state->LastUpdateFrame == frame.Number) continue;
                state->LastUpdateFrame = frame.Number;
                state->Delta = default;
                var c = configs[state->ContentIndex];
                if (c.Kind == 4) continue;
                if (state->ResetPending)
                {
                    if (CanReset(frame, c, state->ContentIndex)) Reset(frame, c, state);
                    continue;
                }
                if (state->Phase == 0)
                {
                    if (c.DetectPlayer && frame.Number >= state->ReadyFrame && HasPassenger(frame, c, *state))
                    { state->Phase = 1; state->ElapsedTicks = -c.InitialTicks; }
                    continue;
                }
                int tick = state->ElapsedTicks + 1;
                var position = Sample(c, tick, out bool completed, out bool returned, out int cycle);
                bool collidable = c.Kind == 0 && !(c.DisableOnComplete && completed && !returned);
                bool teleport = returned || cycle != state->Cycle;
                var delta = position - state->Position;
                if (c.Kind == 0)
                {
                    bool canAdvance = teleport ? CanReset(frame, c, state->ContentIndex) : CanAdvance(frame, c, *state, delta, collidable);
                    // 아래쪽 몸체에 승객이 닿으면 승객만 이동 판정에 맡기고 낙하 경로는 계속 진행한다.
                    if (!canAdvance && (teleport || !c.IsFallingPlatform || delta.Y >= 0))
                    { state->BlockedTicks++; continue; }
                    if (canAdvance && !teleport && state->Collidable && collidable) Transport(frame, c, *state, delta);
                }
                state->Position = position; state->Delta = teleport ? default : delta;
                state->Collidable = collidable; state->Cycle = cycle; state->ElapsedTicks = tick;
                state->HasReturned = returned;
                state->Phase = tick < 0 ? 1 : completed ? 3 : 2;
                state->Angle = c.RotationProfile?.Length > 0
                    ? c.RotationProfile[(frame.Number - frame.FlipFriendsMotionStartedFrame) % c.RotationProfile.Length]
                    : (state->Angle + state->RotationSpeed * frame.DeltaTime) % (FP.Pi * 2);
                if (returned && c.DetectPlayer) Reset(frame, c, state);
            }
        }

        public static void Initialize(Frame frame)
        {
            if (frame.Global->FlipFriendsMotionsInitialized) return;
            var configs = frame.RuntimeConfig.Motions;
            if (configs != null) for (int i = 0; i < configs.Length; i++)
            {
                var c = configs[i]; var e = frame.Create();
                var speed = c.RotationSpeed;
                if (c.RandomRotation)
                {
                    speed += frame.RNG->Next(-c.RandomRange, c.RandomRange);
                    speed = FPMath.Abs(speed) * (frame.RNG->Next(0, 2) == 0 ? -1 : 1);
                }
                frame.Add(e, new FlipFriendsMotion { ContentIndex = i, Position = c.Origin, Collidable = c.Kind == 0 || c.Kind == 4 && c.InitialActive,
                    Phase = c.DetectPlayer ? 0 : 2, ReadyFrame = frame.Number + 12, RotationSpeed = speed * FP.Pi / 180 });
            }
            var buttons = frame.RuntimeConfig.MotionResets;
            if (buttons != null) for (int i = 0; i < buttons.Length; i++) { var e = frame.Create(); frame.Add(e, new FlipFriendsMotionReset { ContentIndex = i }); }
            var switches = frame.RuntimeConfig.StageSwitches;
            if (switches != null) for (int i = 0; i < switches.Length; i++)
            {
                var entity = frame.Create();
                frame.Add(entity, new FlipFriendsStageSwitch { ContentIndex = i });
            }
            FlipFriendsConveyorSystem.Initialize(frame);
            frame.Global->FlipFriendsMotionsInitialized = true;
        }

        private static void SampleSwitches(Frame frame)
        {
            var configs = frame.RuntimeConfig.StageSwitches;
            if (configs == null || configs.Length == 0) return;
            bool hasToggled = false;
            var switches = frame.Filter<FlipFriendsStageSwitch>();
            while (switches.NextUnsafe(out _, out var state))
            {
                var config = configs[state->ContentIndex];
                if (!TryGetSwitchPosition(frame, config, out var buttonCenter))
                {
                    state->Contacts = 0;
                    if (config.IsDoor) state->Active = false;
                    continue;
                }
                int contacts = 0;
                if (config.DetectPlayers)
                {
                    var players = frame.Filter<Transform2D, FlipFriendsPlayer>();
                    while (players.Next(out _, out var transform, out var player))
                    {
                        if (player.IsFinished || FlipFriendsRespawnSystem.IsBlocked(frame, player)) continue;
                        var center = transform.Position + FlipFriendsInteractionSystem.Offset(player);
                        var half = FlipFriendsInteractionSystem.HalfSize(player);
                        bool touching = config.IsDoor ? Overlap(center, half, buttonCenter, config.HalfSize) :
                            !player.Carrier.IsValid && player.IsTouchingCeiling &&
                            FPMath.Abs(center.X - buttonCenter.X) < half.X + config.HalfSize.X - Tolerance &&
                            FPMath.Abs(center.Y + half.Y - buttonCenter.Y + config.HalfSize.Y) <= Tolerance;
                        if (touching) contacts++;
                    }
                }
                if (config.DetectBoxes)
                {
                    var boxes = frame.Filter<Transform2D, FlipFriendsBox>();
                    while (boxes.Next(out _, out var transform, out var box))
                        if (!box.RespawnPending && box.RespawnFrame != frame.Number &&
                            Overlap(transform.Position, box.HalfSize, buttonCenter, config.HalfSize)) contacts++;
                }
                bool isNewHit = state->Contacts == 0 && contacts > 0;
                state->Contacts = contacts;
                if (config.IsDoor)
                {
                    state->Active = contacts > 0;
                    continue;
                }
                // 계속 누를 때만 작성한 반복 간격을 적용하고, 다시 점프하면 버튼 복귀 직후부터 받는다.
                int ready = state->ReadyFrame;
                if (isNewHit && config.CooldownTicks > SwitchRecoveryTicks)
                    ready -= config.CooldownTicks - SwitchRecoveryTicks;
                if (contacts == 0 || frame.Number < ready) continue;
                state->ReadyFrame = frame.Number + config.CooldownTicks;
                // 각 버튼은 따로 복귀하지만 같은 틱의 입력은 전체에 한 번만 적용한다.
                if (hasToggled) continue;
                hasToggled = true;
                if (config.Target < 0) { FlipFriendsConveyorSystem.Toggle(frame, config.ConveyorAnchor); continue; }
                var motions = frame.Filter<FlipFriendsMotion>();
                while (motions.NextUnsafe(out _, out var target))
                    if (target->ContentIndex == config.Target) { target->Cycle ^= 1; break; }
            }
        }

        public static bool TryGetSwitchPosition(Frame frame, FlipFriendsStageSwitchConfig config, out FPVector2 center)
        {
            center = config.Center;
            if (config.CarrierMotion == 0) return true;
            int index = config.CarrierMotion - 1;
            var motions = frame.Filter<FlipFriendsMotion>();
            while (motions.Next(out _, out var state))
            {
                if (state.ContentIndex != index) continue;
                if (!state.Collidable) return false;
                center += state.Position - frame.RuntimeConfig.Motions[index].Origin;
                return true;
            }
            return false;
        }

        private static void ToggleTerrain(Frame f)
        {
            var configs = f.RuntimeConfig.Motions;
            if (configs == null) return;
            for (int i = 0; i < configs.Length; i++)
            {
                var c = configs[i]; if (c.Kind != 4) continue;
                bool first = true;
                for (int j = 0; j < i; j++) if (configs[j].Kind == 4 && configs[j].ToggleGroup == c.ToggleGroup) first = false;
                if (!first) continue;
                // 전체 수동 요청과 자동 위상을 합산한 뒤 한 번만 적용한다.
                bool odd = c.ToggleTicks > 0 && ((f.Number - f.FlipFriendsMotionStartedFrame) / c.ToggleTicks & 1) != 0;
                bool canChange = true;
                bool isDoor = false;
                var switches = f.Filter<FlipFriendsStageSwitch>();
                while (switches.Next(out _, out var button))
                    if (f.RuntimeConfig.StageSwitches[button.ContentIndex].Target == i &&
                        f.RuntimeConfig.StageSwitches[button.ContentIndex].IsDoor)
                    {
                        isDoor = true;
                        odd |= button.Active;
                    }
                var query = f.Filter<FlipFriendsMotion>();
                while (query.Next(out _, out var target))
                    if (target.ContentIndex == i) { odd ^= target.Cycle != 0; break; }
                query = f.Filter<FlipFriendsMotion>();
                while (query.Next(out _, out var s))
                {
                    var part = configs[s.ContentIndex];
                    if (part.Kind != 4 || part.ToggleGroup != c.ToggleGroup || part.InitialActive == odd || s.Collidable) continue;
                    if (!isDoor && !part.OverlaysTerrain && FlipFriendsTerrain.Overlaps(f.RuntimeConfig.TerrainContours, s.Position, part.HalfSize)) canChange = false;
                    var players = f.Filter<Transform2D, FlipFriendsPlayer>();
                    while (players.Next(out _, out var t, out var p)) if (!p.IsFinished && !p.RespawnPending && Overlap(s.Position, part.HalfSize, t.Position + FlipFriendsInteractionSystem.Offset(p), FlipFriendsInteractionSystem.HalfSize(p))) canChange = false;
                    var boxes = f.Filter<Transform2D, FlipFriendsBox>();
                    while (boxes.Next(out _, out var t, out var b)) if (!b.RespawnPending && Overlap(s.Position, part.HalfSize, t.Position, b.HalfSize)) canChange = false;
                    var others = f.Filter<FlipFriendsMotion>();
                    while (others.Next(out _, out var other))
                    {
                        var oc = configs[other.ContentIndex];
                        if (oc.Kind == 4 && oc.ToggleGroup == c.ToggleGroup || oc.HasOneWaySurface || !other.Collidable) continue;
                        if (Overlap(s.Position, part.HalfSize, other.Position, oc.HalfSize)) canChange = false;
                    }
                }
                query = f.Filter<FlipFriendsMotion>();
                while (query.NextUnsafe(out _, out var s))
                {
                    var part = configs[s->ContentIndex]; if (part.Kind != 4 || part.ToggleGroup != c.ToggleGroup) continue;
                    s->Delta = default; s->ElapsedTicks = f.Number - f.FlipFriendsMotionStartedFrame;
                    if (!canChange) { s->BlockedTicks++; continue; }
                    bool active = part.InitialActive != odd;
                    if (s->Collidable != active) s->Revision++;
                    s->Collidable = active; s->Phase = active ? 2 : 0;
                }
                switches = f.Filter<FlipFriendsStageSwitch>();
                while (switches.NextUnsafe(out _, out var button))
                {
                    var config = f.RuntimeConfig.StageSwitches[button->ContentIndex];
                    if (config.Target == i && !config.IsDoor && canChange) button->Active = odd;
                }
            }
        }

        // elapsed는 Unity 시간과 무관한 프레임 상태다. 이징 표도 콘텐츠 해시에 포함된 FP 값만 읽는다.
        public static FPVector2 Sample(FlipFriendsMotionConfig c, int elapsed, out bool completed, out bool returned, out int cycle)
        {
            completed = returned = false; cycle = 0;
            if (elapsed <= 0 || c.Speed <= 0 || c.Kind == 2) return c.Origin;
            if (c.Kind == 1)
            {
                var d = c.Points[1]; var length = d.Magnitude;
                if (length == 0) return c.Origin;
                var travelled = ((FP)elapsed / 60 * c.Speed) % (length * 2);
                return c.Origin + d / length * (travelled <= length ? travelled : length * 2 - travelled);
            }
            int legs = c.Points.Length - 1, legTicks = c.SegmentTicks + c.WaitTicks;
            int end = legs * legTicks - c.WaitTicks;
            if (!c.Cyclic && !c.Repeat && elapsed >= end)
            {
                completed = true; returned = elapsed >= end + c.ReturnTicks;
                return c.Origin + c.Points[returned ? 0 : legs];
            }
            int route = (elapsed - 1) / (legs * legTicks), time = elapsed - route * legs * legTicks;
            int leg = System.Math.Min(legs - 1, time / legTicks), phase = time - leg * legTicks;
            bool reverse = c.Cyclic && (route & 1) != 0;
            int from = reverse ? legs - leg : leg, to = reverse ? from - 1 : from + 1;
            FP t = FPMath.Min(1, (FP)phase / 60 * c.Speed);
            FP scaled = t * 256;
            int index = System.Math.Min(255, (int)scaled);
            var eased = c.Ease[index] + (c.Ease[index + 1] - c.Ease[index]) * (scaled - index);
            cycle = c.Cyclic ? 0 : route;
            return c.Origin + c.Points[from] + (c.Points[to] - c.Points[from]) * eased;
        }

        private static bool Passenger(FlipFriendsMotionConfig c, FlipFriendsMotion s, Transform2D t, FlipFriendsPlayer p)
        {
            var half = FlipFriendsInteractionSystem.HalfSize(p);
            var center = t.Position + FlipFriendsInteractionSystem.Offset(p);
            return s.Collidable && p.IsGrounded && !p.Carrier.IsValid && !p.IsFinished && !p.RespawnPending &&
                FPMath.Abs(center.X - s.Position.X) < half.X + c.HalfSize.X &&
                FPMath.Abs(center.Y - half.Y - s.Position.Y - c.HalfSize.Y) <= Tolerance;
        }

        private static bool HasPassenger(Frame frame, FlipFriendsMotionConfig c, FlipFriendsMotion s)
        {
            var q = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (q.Next(out _, out var t, out var p)) if (Passenger(c, s, t, p) && !FlipFriendsRespawnSystem.IsBlocked(frame, p)) return true;
            return false;
        }

        private static FPVector2 Push(FlipFriendsMotionConfig c, FlipFriendsMotion s, FPVector2 center, FPVector2 half, FPVector2 d)
        {
            var result = default(FPVector2);
            if (d.X != 0 && FPMath.Abs(center.Y - s.Position.Y) < half.Y + c.HalfSize.Y - Tolerance)
            {
                FP sign = FPMath.Sign(d.X), gap = (center.X - s.Position.X) * sign - half.X - c.HalfSize.X;
                if (gap >= -Tolerance && gap < FPMath.Abs(d.X)) result.X = sign * (FPMath.Abs(d.X) - FPMath.Max(0, gap));
            }
            if (d.Y != 0 && FPMath.Abs(center.X - s.Position.X - d.X) < half.X + c.HalfSize.X - Tolerance)
            {
                FP sign = FPMath.Sign(d.Y), gap = (center.Y - s.Position.Y) * sign - half.Y - c.HalfSize.Y;
                if (gap >= -Tolerance && gap < FPMath.Abs(d.Y)) result.Y = sign * (FPMath.Abs(d.Y) - FPMath.Max(0, gap));
            }
            return result;
        }

        private static FPVector2 PlayerDelta(Frame f, FlipFriendsMotionConfig c, FlipFriendsMotion s, Transform2D t, FlipFriendsPlayer p, FPVector2 delta)
        {
            if (FlipFriendsRespawnSystem.IsBlocked(f, p)) return default;
            var input = f.FlipFriendsInput(p.Player);
            bool jumping = input.Jump.IsDown && !p.WasJumpHeld || p.Velocity.Y > 0 || p.IsClimbed;
            if (!jumping && Passenger(c, s, t, p)) return delta;
            if (c.HasOneWaySurface) return default;
            return Push(c, s, t.Position + FlipFriendsInteractionSystem.Offset(p), FlipFriendsInteractionSystem.HalfSize(p), delta);
        }

        private static int CountPlayers(Frame f)
        {
            int count = 0; var q = f.Filter<FlipFriendsPlayer>();
            while (q.Next(out _, out _)) count++;
            return count;
        }

        private static void Body(Frame f, EntityRef e, out FPVector2 center, out FPVector2 half)
        {
            var p = f.Get<FlipFriendsPlayer>(e);
            half = FlipFriendsInteractionSystem.HalfSize(p);
            center = f.Get<Transform2D>(e).Position + FlipFriendsInteractionSystem.Offset(p);
        }

        // 발판 이동이 우선한다. 발판이 옮기거나 미는 플레이어에서 시작해 몸체가 닿은 다른 플레이어를 같은 방향으로 연쇄해 민다.
        // 막을지는 호출자가 지형 검사로 정한다. 복귀 중인 플레이어는 밀지 않는다(이동 판정의 몸체 차단과 같다).
        private static int ResolveMoves(Frame f, FlipFriendsMotionConfig c, FlipFriendsMotion s, FPVector2 d,
            EntityRef* entities, FPVector2* moves, bool* pushable, int capacity)
        {
            int count = 0;
            var q = f.Filter<Transform2D, FlipFriendsPlayer>();
            while (count < capacity && q.Next(out var e, out var t, out var p))
            {
                if (p.Carrier.IsValid || p.IsFinished || p.RespawnPending) continue;
                entities[count] = e; moves[count] = PlayerDelta(f, c, s, t, p, d);
                pushable[count] = !FlipFriendsRespawnSystem.IsBlocked(f, p); count++;
            }
            ChainPush(f, entities, moves, pushable, count, true);
            ChainPush(f, entities, moves, pushable, count, false);
            return count;
        }

        // 이동량은 필요한 최대치로만 커지고 X를 수렴시킨 뒤 Y를 수렴시키므로 엔티티 순회 순서와 결과가 무관하다.
        // 연쇄 길이는 인원-1 이하라 인원수만큼 반복하면 수렴한다.
        private static void ChainPush(Frame f, EntityRef* entities, FPVector2* moves, bool* pushable, int count, bool horizontal)
        {
            for (int pass = 0; pass < count; pass++)
            {
                bool changed = false;
                for (int i = 0; i < count; i++)
                {
                    FP amount = horizontal ? moves[i].X : moves[i].Y;
                    if (amount == 0) continue;
                    FP sign = FPMath.Sign(amount), reach = FPMath.Abs(amount);
                    Body(f, entities[i], out var center, out var half);
                    if (!horizontal) center.X += moves[i].X;
                    for (int j = 0; j < count; j++)
                    {
                        if (j == i || !pushable[j]) continue;
                        Body(f, entities[j], out var other, out var otherHalf);
                        if (!horizontal) other.X += moves[j].X;
                        var gapVector = other - center;
                        FP cross = horizontal ? gapVector.Y : gapVector.X;
                        if (FPMath.Abs(cross) >= (horizontal ? half.Y + otherHalf.Y : half.X + otherHalf.X) - Tolerance) continue;
                        FP gap = (horizontal ? gapVector.X : gapVector.Y) * sign - (horizontal ? half.X + otherHalf.X : half.Y + otherHalf.Y);
                        if (gap < -Tolerance || gap >= reach) continue;
                        FP current = (horizontal ? moves[j].X : moves[j].Y) * sign, need = reach - FPMath.Max(0, gap);
                        // 반대 방향으로 움직이는 몸체는 덮어쓰지 않고 최종 겹침 검사에 맡긴다.
                        if (current < 0 || current >= need) continue;
                        if (horizontal) moves[j].X = sign * need; else moves[j].Y = sign * need;
                        changed = true;
                    }
                }
                if (!changed) return;
            }
        }

        private static bool FitsSweep(Frame f, FPVector2 center, FPVector2 half, FPVector2 d, int ignored, bool isBox = false)
        {
            if (FlipFriendsMovementSystem.LimitAxis(f, center, d.X, true, half, ignored, isBox) != d.X) return false;
            center.X += d.X;
            return FlipFriendsMovementSystem.LimitAxis(f, center, d.Y, false, half, ignored, isBox) == d.Y;
        }

        private static bool CanAdvance(Frame f, FlipFriendsMotionConfig c, FlipFriendsMotion s, FPVector2 d, bool collidable)
        {
            if (!collidable || !s.Collidable || d == default) return true;
            bool oneWay = c.HasOneWaySurface;
            if (!oneWay && !FitsSweep(f, s.Position, c.HalfSize, d, s.ContentIndex)) return false;
            int capacity = CountPlayers(f);
            var entities = stackalloc EntityRef[capacity]; var moves = stackalloc FPVector2[capacity]; var pushable = stackalloc bool[capacity];
            int count = ResolveMoves(f, c, s, d, entities, moves, pushable, capacity);
            for (int i = 0; i < count; i++)
            {
                var move = moves[i];
                if (oneWay && move == default) continue;
                var t = f.Get<Transform2D>(entities[i]); var p = f.Get<FlipFriendsPlayer>(entities[i]);
                var center = t.Position + FlipFriendsInteractionSystem.Offset(p); var half = FlipFriendsInteractionSystem.HalfSize(p);
                if (!FitsSweep(f, center, half, move, s.ContentIndex)) return false;
                if (p.Held.IsValid)
                {
                    bool isPlayer = f.TryGet<FlipFriendsPlayer>(p.Held, out var held);
                    var h = isPlayer ? FlipFriendsInteractionSystem.HalfSize(held) : f.Get<FlipFriendsBox>(p.Held).HalfSize;
                    var at = t.Position + FlipFriendsInteractionSystem.HeldOffset + (isPlayer ? FlipFriendsInteractionSystem.Offset(held) : default);
                    if (!FitsSweep(f, at, h, move, s.ContentIndex, isBox: !isPlayer) || !oneWay && Overlap(at + move, h, s.Position + d, c.HalfSize)) return false;
                }
                if (!oneWay && Overlap(center + move, half, s.Position + d, c.HalfSize)) return false;
                // 연쇄 밀기 뒤에도 몸체가 겹치면(반대 방향 충돌 등) 발판을 대기시킨다.
                for (int j = 0; j < count; j++)
                {
                    if (j == i || entities[j] == p.Held) continue;
                    Body(f, entities[j], out var oc, out var oh);
                    if (Overlap(center + move, half, oc + moves[j], oh)) return false;
                }
                var boxes = f.Filter<Transform2D, FlipFriendsBox>();
                while (boxes.Next(out _, out var bt, out var b)) if (!b.Carrier.IsValid && !b.RespawnPending && Overlap(center + move, half, bt.Position, b.HalfSize)) return false;
            }
            if (oneWay) return true;
            // 원본 느슨한 상자에는 탑승 운반을 추가하지 않는다. 밀어 겹칠 때는 발판을 대기시킨다.
            var loose = f.Filter<Transform2D, FlipFriendsBox>();
            while (loose.Next(out _, out var bt, out var b)) if (!b.Carrier.IsValid && !b.RespawnPending &&
                (Push(c, s, bt.Position, b.HalfSize, d) != default || Overlap(bt.Position, b.HalfSize, s.Position + d, c.HalfSize))) return false;
            return true;
        }

        private static void Transport(Frame f, FlipFriendsMotionConfig c, FlipFriendsMotion s, FPVector2 d)
        {
            int capacity = CountPlayers(f);
            var entities = stackalloc EntityRef[capacity]; var moves = stackalloc FPVector2[capacity]; var pushable = stackalloc bool[capacity];
            int count = ResolveMoves(f, c, s, d, entities, moves, pushable, capacity);
            for (int i = 0; i < count; i++)
            {
                if (!pushable[i]) continue;
                var t = f.Unsafe.GetPointer<Transform2D>(entities[i]); var p = f.Unsafe.GetPointer<FlipFriendsPlayer>(entities[i]);
                var move = moves[i];
                t->Position += move; p->PreviousPosition += move;
                if (p->Held.IsValid) f.Unsafe.GetPointer<Transform2D>(p->Held)->Position = t->Position + FlipFriendsInteractionSystem.HeldOffset;
            }
        }

        private static bool CanReset(Frame f, FlipFriendsMotionConfig c, int ignored)
        {
            if (c.HasOneWaySurface) return true;
            if (Overlaps(f, c.Origin, c.HalfSize, ignored) || FlipFriendsTerrain.Overlaps(f.RuntimeConfig.TerrainContours, c.Origin, c.HalfSize)) return false;
            var q = f.Filter<Transform2D, FlipFriendsPlayer>();
            while (q.Next(out _, out var t, out var p)) if (!p.IsFinished && !p.RespawnPending && Overlap(c.Origin, c.HalfSize, t.Position + FlipFriendsInteractionSystem.Offset(p), FlipFriendsInteractionSystem.HalfSize(p))) return false;
            var boxes = f.Filter<Transform2D, FlipFriendsBox>();
            while (boxes.Next(out _, out var t, out var b)) if (!b.RespawnPending && Overlap(c.Origin, c.HalfSize, t.Position, b.HalfSize)) return false;
            return true;
        }

        private static void Reset(Frame f, FlipFriendsMotionConfig c, FlipFriendsMotion* s)
        {
            s->Position = c.Origin; s->Delta = default; s->ElapsedTicks = 0; s->Phase = c.DetectPlayer ? 0 : 2;
            s->ReadyFrame = f.Number + 12; s->Revision++; s->Cycle = 0; s->Angle = 0;
            s->Collidable = c.Kind == 0; s->ResetPending = false; s->HasReturned = false;
        }

        private static void Buttons(Frame f)
        {
            var configs = f.RuntimeConfig.MotionResets;
            if (configs == null) return;
            var q = f.Filter<FlipFriendsMotionReset>();
            while (q.NextUnsafe(out _, out var s))
            {
                var c = configs[s->ContentIndex]; int contacts = 0;
                var p = f.Filter<Transform2D, FlipFriendsPlayer>();
                while (p.Next(out _, out var t, out var state))
                {
                    if (state.IsFinished || state.Carrier.IsValid || FlipFriendsRespawnSystem.IsBlocked(f, state)) continue;
                    var center = t.Position + FlipFriendsInteractionSystem.Offset(state); var half = FlipFriendsInteractionSystem.HalfSize(state);
                    bool touching = c.IsTrigger ? Overlap(center, half, c.Center, c.HalfSize) :
                        FPMath.Abs(center.X - c.Center.X) < half.X + c.HalfSize.X && center.Y < c.Center.Y && FPMath.Abs(center.Y + half.Y - c.Center.Y + c.HalfSize.Y) <= FlipFriendsInteractionSystem.Skin;
                    if (touching) contacts |= 1 << (int)state.Player;
                }
                if (contacts != 0 && s->Contacts == 0)
                {
                    var motions = f.Filter<FlipFriendsMotion>();
                    while (motions.NextUnsafe(out _, out var motion)) if (motion->ContentIndex == c.Target) motion->ResetPending = true;
                }
                s->Contacts = contacts;
            }
        }

        public static bool Overlap(FPVector2 a, FPVector2 ah, FPVector2 b, FPVector2 bh) => FPMath.Abs(a.X - b.X) < ah.X + bh.X && FPMath.Abs(a.Y - b.Y) < ah.Y + bh.Y;

        public static bool Overlaps(Frame f, FPVector2 center, FPVector2 half, int ignored = -1)
        {
            var configs = f.RuntimeConfig.Motions;
            if (configs != null)
            {
                var q = f.Filter<FlipFriendsMotion>();
                while (q.Next(out _, out var s))
                    if (s.ContentIndex != ignored && s.Collidable && !configs[s.ContentIndex].HasOneWaySurface &&
                        Overlap(center, half, s.Position, configs[s.ContentIndex].HalfSize)) return true;
            }
            var resets = f.RuntimeConfig.MotionResets;
            if (resets != null) foreach (var r in resets) if (!r.IsTrigger && Overlap(center, half, r.Center, r.HalfSize)) return true;
            var switches = f.RuntimeConfig.StageSwitches;
            if (switches != null) foreach (var s in switches)
                if (!s.IsDoor && (s.CarrierMotion == 0 || s.CarrierMotion != ignored + 1) &&
                    TryGetSwitchPosition(f, s, out var at) && Overlap(center, half, at, s.HalfSize)) return true;
            return false;
        }

        public static FP Limit(Frame f, FPVector2 center, FPVector2 half, FP amount, bool horizontal, int ignored = -1)
        {
            if (amount == 0) return amount;
            FP sign = FPMath.Sign(amount), allowed = FPMath.Abs(amount);
            void Test(FPVector2 at, FPVector2 size)
            {
                var d = at - center;
                if (FPMath.Abs(horizontal ? d.Y : d.X) >= (horizontal ? half.Y + size.Y : half.X + size.X) - Tolerance) return;
                var gap = (horizontal ? d.X : d.Y) * sign - (horizontal ? half.X + size.X : half.Y + size.Y);
                if (gap >= -Tolerance) allowed = FPMath.Min(allowed, FPMath.Max(0, gap));
            }
            var configs = f.RuntimeConfig.Motions;
            if (configs != null)
            {
                var q = f.Filter<FlipFriendsMotion>();
                while (q.Next(out _, out var s))
                {
                    if (s.ContentIndex == ignored || !s.Collidable) continue;
                    var c = configs[s.ContentIndex];
                    if (!c.HasOneWaySurface) Test(s.Position, c.HalfSize);
                    else if (ignored < 0 && !horizontal && amount < 0 &&
                        FPMath.Abs(center.X - s.Position.X) < half.X + c.HalfSize.X)
                    {
                        FP gap = center.Y - half.Y - s.Position.Y - c.HalfSize.Y;
                        if (gap >= 0) allowed = FPMath.Min(allowed, gap);
                    }
                }
            }
            var resets = f.RuntimeConfig.MotionResets;
            if (resets != null) foreach (var r in resets) if (!r.IsTrigger) Test(r.Center, r.HalfSize);
            var switches = f.RuntimeConfig.StageSwitches;
            if (switches != null) foreach (var s in switches)
                if (!s.IsDoor && (s.CarrierMotion == 0 || s.CarrierMotion != ignored + 1) &&
                    TryGetSwitchPosition(f, s, out var at)) Test(at, s.HalfSize);
            return allowed * sign;
        }

        public static FlipFriendsTrapConfig TrapAt(Frame f, FlipFriendsTrapConfig trap)
        {
            var configs = f.RuntimeConfig.Motions;
            if (configs == null) return trap;
            var q = f.Filter<FlipFriendsMotion>();
            while (q.Next(out _, out var s))
            {
                var c = configs[s.ContentIndex];
                if (c.Kind == 0 || c.Kind == 4 || c.Id != trap.Id) continue;
                FP sin = FPMath.Sin(s.Angle), cos = FPMath.Cos(s.Angle);
                var offset = trap.Center - c.Origin;
                trap.Center = s.Position + new FPVector2(offset.X * cos - offset.Y * sin, offset.X * sin + offset.Y * cos);
                var vertices = new FPVector2[trap.Vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    var v = trap.Vertices[i] - c.Origin;
                    vertices[i] = s.Position + new FPVector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
                }
                trap.Vertices = vertices; trap.Origin = s.Position;
                return trap;
            }
            return trap;
        }
    }
}
