using System;
using Quantum;
using UnityEngine;

namespace FlipFriends.Network
{
    internal sealed class QuantumSlimeEffects : IDisposable
    {
        private enum Mark { Trail = -1, Dust, Impact, Heart, Sparkle }
        private struct Particle
        {
            public SpriteRenderer View;
            public Mark Kind;
            public int Start, Lifetime;
            public Vector2 Origin, Travel;
            public Vector3 Scale;
            public Color Color;
        }

        // 네 명이 동시에 착지·상호작용해도 표시 객체가 끝없이 늘어나지 않게 한다.
        private const int Capacity = QuantumGameContent.MaxPlayers * 16;
        private const float LandingSpeed = 3f;
        private const float RunThreshold = 4.5f;
        private const float AirThreshold = 9f;
        private const int TrailInterval = 3;
        private static readonly int Cell = Shader.PropertyToID("_Cell");
        private readonly Particle[] particles = new Particle[Capacity];
        private readonly MaterialPropertyBlock properties = new();
        private readonly Transform root;
        private readonly Sprite quad;
        private readonly Material material;
        private int count;

        public QuantumSlimeEffects(Transform parent, Sprite quad, Material material)
        {
            root = new GameObject("Slime Effects").transform;
            root.SetParent(parent, false);
            this.quad = quad;
            this.material = material;
        }

        public void OnVerified(Frame frame, Vector2 center, in FlipFriendsPlayer player, in FlipFriendsPlayer previous)
        {
            if (player.IsFinished && !previous.IsFinished)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = (i * 45 + 22.5f) * Mathf.Deg2Rad;
                    var ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Emit(Mark.Sparkle, frame.Number, 30 + i % 2 * 8, center, ray * 1.15f + Vector2.up * 0.8f, 0.55f);
                }
            }
            if (player.IsFinished || player.RespawnPending || previous.RespawnPending ||
                player.RespawnCount != previous.RespawnCount || player.Carrier.IsValid) return;

            int tick = frame.Number;
            if (player.DamageCount > previous.DamageCount)
            {
                // 지면에서는 발판 아래로 불꽃이 파고들지 않게 위쪽 부채꼴로 흩뿌린다.
                var impact = player.IsGrounded ? center + Vector2.up * 0.16f : center;
                Emit(Mark.Impact, tick, 13, impact, Vector2.zero, 1.86f);
                for (int i = 0; i < 5; i++)
                {
                    float angle = (player.IsGrounded ? i * 42 + 6 : i * 72 + 18) * Mathf.Deg2Rad;
                    var ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Emit(Mark.Impact, tick, 19, impact + ray * 0.35f, ray * 0.95f, 0.42f);
                }
                return;
            }

            if (player.IsGrounded && !previous.IsGrounded && !previous.Carrier.IsValid &&
                previous.Velocity.Y.AsFloat < -LandingSpeed)
            {
                float size = Mathf.Lerp(0.32f, 0.58f, Mathf.InverseLerp(LandingSpeed, 15, -previous.Velocity.Y.AsFloat));
                for (int side = -1; side <= 1; side += 2)
                {
                    var foot = center + new Vector2(side * 0.36f, -0.39f);
                    Emit(Mark.Dust, tick, 17, foot, new Vector2(side * 0.63f, 0.23f), size);
                    Emit(Mark.Dust, tick, 12, foot, new Vector2(side * 0.91f, 0.06f), size * 0.56f);
                }
            }

            if (player.PickupCount > previous.PickupCount && player.Held.IsValid && frame.Has<FlipFriendsPlayer>(player.Held))
            {
                Emit(Mark.Heart, tick, 36, center + Vector2.up * 1.62f, Vector2.up * 0.68f, 0.65f);
                for (int side = -1; side <= 1; side += 2)
                    Emit(Mark.Sparkle, tick, 21, center + new Vector2(side * 0.42f, 0.6f), new Vector2(side * 0.35f, 0.67f), 0.4f);
            }
            if (player.ThrowCount > previous.ThrowCount && previous.Held.IsValid && frame.Has<FlipFriendsPlayer>(previous.Held))
            {
                var start = center + Vector2.up * 0.95f;
                for (int i = 0; i < 4; i++)
                    Emit(Mark.Sparkle, tick, 14 + i * 3, start, new Vector2(player.Facing * (0.22f + i * 0.43f), 1.45f - i * 0.35f), 0.52f);
            }
        }

        public void Trail(int tick, in FlipFriendsPlayer player, SpriteRenderer body, ref int lastTrail)
        {
            if (tick - lastTrail < TrailInterval || player.Carrier.IsValid || player.IsClimbed || player.ShrinkTicks > 0) return;
            if (Mathf.Abs(player.Velocity.X.AsFloat) < RunThreshold && Mathf.Abs(player.Velocity.Y.AsFloat) < AirThreshold) return;
            lastTrail = tick;
            Emit(Mark.Trail, tick, 10, body.transform.position, Vector2.zero, 1, body);
        }

        private void Emit(Mark kind, int tick, int lifetime, Vector2 origin, Vector2 travel, float size, SpriteRenderer body = null)
        {
            if (count == Capacity) return;
            ref var p = ref particles[count++];
            if (p.View == null)
            {
                p.View = new GameObject("Slime FX").AddComponent<SpriteRenderer>();
                p.View.transform.SetParent(root, false);
                p.View.sharedMaterial = material;
            }
            p.Kind = kind;
            p.Start = tick;
            p.Lifetime = lifetime;
            p.Origin = origin;
            p.Travel = travel;
            p.Color = body != null ? body.color : Color.white;
            if (kind == Mark.Trail) p.Color.a *= 0.32f;
            if (kind == Mark.Dust) p.Color.a = 0.84f;
            p.Scale = body != null ? body.transform.localScale : new Vector3(size, size, 1);
            p.View.sprite = body != null ? body.sprite : quad;
            p.View.flipX = body != null && body.flipX;
            p.View.sortingOrder = kind == Mark.Trail ? 8 : 9;
            properties.SetFloat(Cell, (int)kind);
            p.View.SetPropertyBlock(properties);
            p.View.enabled = true;
        }

        public void Draw(int verifiedTick, int predictedTick)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                ref var p = ref particles[i];
                // 잔상은 몸과 같은 예측 시간을, 단발성 효과는 확정 시간을 따른다.
                int age = (p.Kind == Mark.Trail ? predictedTick : verifiedTick) - p.Start;
                if (age < 0 || age >= p.Lifetime)
                {
                    p.View.enabled = false;
                    var free = p.View;
                    p = particles[--count];
                    particles[count].View = free;
                    continue;
                }
                float t = age / (float)p.Lifetime;
                float ease = t * (2 - t);
                var position = p.Origin + p.Travel * ease;
                if (p.Kind == Mark.Impact && p.Travel != Vector2.zero) position.y -= 0.35f * t * t;
                float scale = p.Kind == Mark.Trail ? 1 - 0.27f * t :
                    Mathf.Lerp(0.65f, 1, Mathf.Min(age / 3f, 1)) * (1 - 0.65f * t * t);
                var tint = p.Color;
                tint.a *= p.Kind == Mark.Trail ? 1 - ease : 1 - t * t;
                p.View.transform.position = position;
                p.View.transform.localScale = p.Scale * scale;
                p.View.color = tint;
            }
        }

        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
