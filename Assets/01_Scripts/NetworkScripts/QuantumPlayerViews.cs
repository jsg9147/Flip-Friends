using System;
using System.Collections.Generic;
using Quantum;
using UnityEngine;

namespace FlipFriends.Network
{
    public sealed class QuantumPlayerViews : IDisposable
    {
        private enum Pose { Idle, Move, Rise, Fall, Climb, Hurt, Shrink }
        private sealed class PlayerView
        {
            public SpriteRenderer Body;
            public SpriteRenderer Face;
            public Pose Pose;
            public int PoseStart;
            public int Landing = -100;
            public int LastFrame = -1;
            public int LastTrail = -1;
        }

        private readonly Dictionary<EntityRef, PlayerView> views = new();
        private readonly HashSet<EntityRef> active = new();
        private readonly List<EntityRef> removed = new();
        private readonly Material gel;
        private readonly MaterialPropertyBlock properties = new();
        private readonly SlimeExpressions expressions;
        private static readonly int HighlightHeight = Shader.PropertyToID("_HighlightHeight");
        private readonly Transform parent;
        private readonly Sprite sprite;
        private readonly bool ownsSprite;
        private readonly AnimationClip[] clips;
        private readonly Color localColor;
        private static readonly Color[] Colors = { Color.cyan, Color.yellow, new(1f, 0.5f, 0.7f), new(0.65f, 1f, 0.4f) };
        public int Count => views.Count;
        internal QuantumSlimeEffects Effects { get; set; }

        public QuantumPlayerViews(Transform parent, Sprite sprite = null, AnimationClip[] clips = null, Material gel = null, SlimeExpressions expressions = null)
        {
            this.parent = parent;
            this.gel = gel;
            this.expressions = expressions;
            this.clips = clips;
            localColor = PlayerColorPalette.ReadSavedColor();
            ownsSprite = sprite == null;
            this.sprite = sprite != null ? sprite : Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2, 1);
        }

        public void Draw(Frame frame, PlayerRef? colorOwner = null)
        {
            active.Clear();
            var players = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (players.Next(out var entity, out var transform, out var player))
            {
                active.Add(entity);
                if (!views.TryGetValue(entity, out var state))
                {
                    var root = new GameObject($"Slime {player.Player}");
                    root.transform.SetParent(parent, false);
                    var renderer = root.AddComponent<SpriteRenderer>();
                    // 비레거시 클립으로 SpriteRenderer를 샘플링하려면 Animator가 필요하다.
                    if (clips?.Length == 7) root.AddComponent<Animator>();
                    renderer.sprite = sprite;
                    renderer.color = Colors[(int)player.Player % Colors.Length];
                    renderer.sortingOrder = 10;
                    if (gel != null) renderer.sharedMaterial = gel;
                    state = new PlayerView { Body = renderer, Face = expressions?.Attach(renderer) };
                    views.Add(entity, state);
                }
                var body = state.Body;
                var view = body.gameObject;
                view.SetActive(!player.IsFinished && !player.RespawnPending);
                if (!view.activeSelf)
                {
                    state.LastFrame = -1;
                    continue;
                }
                int tick = frame.Number;
                Pose pose = SelectPose(player, tick);
                if (state.LastFrame < 0 || tick < state.LastFrame)
                {
                    state.PoseStart = tick;
                    state.Landing = -100;
                    state.LastTrail = tick;
                }
                else if (state.Pose != pose)
                {
                    if (state.Pose == Pose.Fall && player.IsGrounded) state.Landing = tick;
                    state.PoseStart = tick;
                }
                state.Pose = pose;
                state.LastFrame = tick;
                int age = tick - state.PoseStart;
                if (clips?.Length == 7)
                {
                    var clip = clips[(int)pose];
                    if (clip != null && clip.length > 0)
                    {
                        float time = pose == Pose.Shrink ? (30 - player.ShrinkTicks) / 60f : age / 60f;
                        bool loop = pose is Pose.Idle or Pose.Move or Pose.Climb;
                        clip.SampleAnimation(view, loop ? time % clip.length : Mathf.Min(time, clip.length - 0.001f));
                    }
                }
                if (body.sprite == null) body.sprite = sprite;
                view.transform.position = new Vector3(transform.Position.X.AsFloat, transform.Position.Y.AsFloat, 0);
                // 피격 연출은 이벤트가 아니라 프레임의 무적 틱에서 다시 계산한다. 예측 재시뮬레이션으로 중복 재생되지 않는다.
                var color = colorOwner == player.Player ? localColor : Colors[(int)player.Player % Colors.Length];
                if (player.InvincibleTicks > 0 && player.InvincibleTicks / 6 % 2 == 1) color.a = 0.35f;
                body.color = color;
                ApplyPose(state, player, tick, age);
                Effects?.Trail(tick, player, body, ref state.LastTrail);
            }
            removed.Clear();
            foreach (var pair in views)
                if (!active.Contains(pair.Key)) { UnityEngine.Object.Destroy(pair.Value.Body.gameObject); removed.Add(pair.Key); }
            foreach (var entity in removed) views.Remove(entity);
        }

        private static Pose SelectPose(FlipFriendsPlayer player, int tick)
        {
            if (player.DamageCount > 0 && tick - player.DamageFrame < 15) return Pose.Hurt;
            if (player.ShrinkTicks > 0) return Pose.Shrink;
            if (player.Carrier.IsValid) return Pose.Idle;
            if (player.IsClimbed) return Pose.Climb;
            if (!player.IsGrounded) return player.Velocity.Y > 0 ? Pose.Rise : Pose.Fall;
            return player.Velocity.X != 0 ? Pose.Move : Pose.Idle;
        }

        private void ApplyPose(PlayerView state, FlipFriendsPlayer player, int tick, int age)
        {
            var body = state.Body;
            bool carried = player.Carrier.IsValid;
            bool resting = (state.Pose is Pose.Idle or Pose.Move) && !carried;
            int landingAge = tick - state.Landing;
            bool landing = resting && landingAge < 10;
            float stretch = state.Pose switch
            {
                Pose.Rise => 0.13f * Mathf.Clamp01(1 - age / 14f),
                Pose.Fall => 0.08f * Mathf.Clamp01(age / 16f),
                Pose.Hurt => -0.12f * Mathf.Clamp01(1 - age / 10f),
                _ => 0
            };
            if (landing) stretch = landingAge < 4 ? -0.15f * (1 - landingAge / 4f)
                : 0.045f * Mathf.Sin((landingAge - 4) * Mathf.PI / 6);
            if (player.Held.IsValid && resting) stretch -= 0.045f;

            var size = body.sprite.bounds.size;
            float width = player.ShrinkTicks > 0 ? 0.8f : 1 - stretch * 0.65f;
            float height = player.ShrinkTicks > 0 ? 0.5f : 1 + stretch;
            // 자식 표정과 몸의 광택을 같은 축으로 반전한다.
            body.flipX = false;
            float facing = player.Facing < 0 ? -1f : 1f;
            body.transform.localScale = new Vector3(facing * width / size.x, height / size.y, 1);

            // 압축 시 발 위치를 고정해 발판에 파묻히거나 뜨지 않게 한다.
            if (player.IsGrounded || player.ShrinkTicks > 0)
                body.transform.position += Vector3.up * ((height - 1) * 0.5f);

            if (state.Face == null) return;
            bool isBlinking = (tick + (int)player.Player * 43) % 191 < 6;
            Sprite expression = state.Pose switch
            {
                Pose.Climb => null,
                Pose.Hurt or Pose.Shrink => expressions.Strain,
                Pose.Rise => expressions.Cheer,
                Pose.Fall => expressions.Surprise,
                _ when carried => expressions.Cheer,
                _ when player.Held.IsValid => expressions.Strain,
                _ when landing => expressions.Cheer,
                _ => isBlinking ? expressions.Blink : expressions.Smile
            };
            float eyeHeight = state.Pose switch
            {
                Pose.Rise => 0.48f,
                Pose.Fall => 0.39f,
                Pose.Shrink or Pose.Climb => 0.33f,
                _ => SlimeExpressions.IdleHeight
            };
            SlimeExpressions.SetPose(state.Face, expression, eyeHeight, body.color.a);
            properties.SetFloat(HighlightHeight, eyeHeight + 0.20f);
            body.SetPropertyBlock(properties);
        }

        public void Dispose()
        {
            foreach (var view in views.Values) if (view.Body != null) UnityEngine.Object.Destroy(view.Body.gameObject);
            views.Clear();
            if (ownsSprite) UnityEngine.Object.Destroy(sprite);
        }
    }
}
