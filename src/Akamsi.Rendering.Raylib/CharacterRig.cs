using System.Numerics;
using Akamsi.Engine;
using Raylib_cs;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Rendering;

/// <summary>
/// Stylized semi-realistic articulated humanoid rig using Blender-sculpted anatomical body parts,
/// Indonesian everyday &amp; Hajj/Umrah pilgrimage attire (Ihram with Idhtiba, Muslimah Abaya &amp; Khimar,
/// PPIH reflective officer vest, Batik, Kebaya, Sarong, Peci, Hijab), expressive blinking faces,
/// smooth walk/run/pray/istilam/emote kinematics, and sculpted folklore ghosts (pocong, kuntilanak).
/// </summary>
public sealed unsafe class CharacterRig(RenderAssets assets)
{
    private Material _mat = assets.LitMaterial;
    private readonly bool _hasSculpted = assets.CharMeshes.ContainsKey("char_head");

    private void Draw(Mesh mesh, in Matrix4x4 m, Vector3 color, float alpha = 1f)
    {
        _mat.Maps[(int)MaterialMapIndex.Albedo].Color = new Color(
            (byte)Math.Clamp(color.X * 255, 0, 255),
            (byte)Math.Clamp(color.Y * 255, 0, 255),
            (byte)Math.Clamp(color.Z * 255, 0, 255),
            (byte)Math.Clamp(alpha * 255, 0, 255));
        Raylib.DrawMesh(mesh, _mat, Matrix4x4.Transpose(m));
    }

    private void DrawPart(string key, in Matrix4x4 m, Vector3 color, float alpha = 1f)
    {
        if (assets.CharMeshes.TryGetValue(key, out var mesh))
            Draw(mesh, m, color, alpha);
    }

    private static Matrix4x4 S(float x, float y, float z) => Matrix4x4.CreateScale(x, y, z);
    private static Matrix4x4 S(float s) => Matrix4x4.CreateScale(s, s, s);
    private static Matrix4x4 T(float x, float y, float z) => Matrix4x4.CreateTranslation(x, y, z);
    private static Matrix4x4 T(Vector3 v) => Matrix4x4.CreateTranslation(v);

    public void Draw(in Appearance a, in CharacterBody body, in Transform t, float time, int seed, float highlight = 0f, float alpha = 1f)
    {
        if (TryDrawRodin(a, body, t, time, seed, highlight, alpha))
            return;
        if (a.IsGhost && a.Outfit == OutfitStyle.Shroud)
        {
            DrawPocong(a, body, t, time, seed, highlight, alpha);
            return;
        }
        if (a.Outfit == OutfitStyle.ButoIjo)
        {
            DrawButoIjo(a, body, t, time, seed, highlight, alpha);
            return;
        }
        if (a.Outfit == OutfitStyle.Spirit)
        {
            DrawLelembut(a, body, t, time, seed, highlight, alpha);
            return;
        }
        if (!_hasSculpted)
        {
            DrawLegacyFallback(a, body, t, time, seed, highlight, alpha);
            return;
        }

        float h = a.Body switch { BodyShape.Child => 0.74f, BodyShape.Tall => 1.09f, BodyShape.Elder => 0.94f, _ => 1.0f };
        float w = a.Body switch { BodyShape.Stout => 1.22f, BodyShape.Slim => 0.88f, BodyShape.Child => 0.86f, _ => 1.0f };
        float headSc = a.Body == BodyShape.Child ? 1.12f : 1.0f;

        float speed = body.AnimSpeed01;
        float ph = body.AnimPhase;
        float moveWeight = MathF.Min(1f, speed * 3f);
        float swing = MathF.Sin(ph) * (0.28f + speed * 0.52f) * moveWeight;
        float bob = MathF.Abs(MathF.Sin(ph)) * 0.048f * moveWeight;
        float breathe = MathF.Sin(time * 2.1f + seed) * 0.012f;
        float hover = a.IsGhost ? 0.34f + MathF.Sin(time * 1.7f + seed) * 0.12f : 0f;
        float lean = speed * 0.10f + (a.Body == BodyShape.Elder ? 0.10f : 0f);
        float hipSway = MathF.Sin(ph) * 0.03f * moveWeight;

        var root = Matrix4x4.CreateRotationY(body.Yaw) * T(t.Position + new Vector3(0, bob + hover, 0));
        float hlMul = 1f + highlight * 0.25f;
        Vector3 skin = a.Skin * hlMul;
        Vector3 shirt = a.Shirt * hlMul;
        Vector3 pants = a.Pants * hlMul;
        Vector3 hair = a.Hair * hlMul;
        Vector3 accent = a.Accent * hlMul;
        Vector3 shoeCol = new Vector3(0.18f, 0.17f, 0.19f) * hlMul;

        // Emote shaping (character faces +Z: side=-1 is RIGHT arm, side=+1 is LEFT arm; negative X-pitch swings forward & up!)
        float armRightPitch = -swing, armLeftPitch = swing, armRightRoll = 0.07f, armLeftRoll = -0.07f;
        float customElbowL = 0f, customElbowR = 0f;
        float mouthOpen = 0.15f, browRaise = 0f, shake = 0f, extraHeadPitch = 0f;
        switch (body.Emote)
        {
            case Emotes.Wave:
                armRightPitch = -2.55f; armRightRoll = 0.32f + MathF.Sin(time * 12f) * 0.28f; mouthOpen = 0.5f; break;
            case Emotes.Laugh:
                shake = MathF.Sin(time * 28f) * 0.025f; mouthOpen = 0.85f + MathF.Sin(time * 18f) * 0.2f; browRaise = 0.012f; break;
            case Emotes.Panic:
                armRightPitch = -2.65f + MathF.Sin(time * 18f) * 0.4f; armLeftPitch = -2.65f + MathF.Cos(time * 18f) * 0.4f;
                mouthOpen = 1f; browRaise = 0.018f; break;
            case Emotes.Cheer:
                armRightPitch = armLeftPitch = -2.75f; armRightRoll = 0.35f; armLeftRoll = -0.35f; mouthOpen = 0.75f; break;
            case Emotes.Shrug:
                armRightRoll = 0.75f; armLeftRoll = -0.75f; armRightPitch = armLeftPitch = -0.55f; browRaise = 0.014f; break;
            case Emotes.Think:
                armRightPitch = -1.85f; armRightRoll = -0.40f; customElbowR = -1.20f; mouthOpen = 0.05f; break;
            case Emotes.Pray:
                // Both hands raised gently forward in doa (supplication) with head respectfully bowed
                armRightPitch = armLeftPitch = -0.85f;
                armRightRoll = -0.18f; armLeftRoll = 0.18f;
                customElbowL = customElbowR = -1.05f;
                extraHeadPitch = 0.18f;
                mouthOpen = 0.22f;
                break;
            case Emotes.Istilam:
                // Right arm (-X) raised cleanly toward Hajar Aswad / stoning the Jamrah
                armRightPitch = -2.35f;
                armRightRoll = 0.18f;
                customElbowR = -0.25f;
                mouthOpen = 0.35f;
                break;
        }

        float hipY = 0.90f * h;
        float thighLen = 0.42f * h;
        float shinLen = 0.385f * h;
        var torsoRoot = Matrix4x4.CreateRotationZ(hipSway) * Matrix4x4.CreateRotationX(lean) * T(shake, hipY, 0) * root;

        bool isIhram = a.Outfit == OutfitStyle.Ihram;
        bool isIdhtiba = isIhram && a.Accessory == 7;
        bool isMuslimahAbaya = !a.IsGhost && a.Outfit == OutfitStyle.WhiteDress;
        bool isPpihOfficer = a.Outfit == OutfitStyle.Uniform && a.Accessory == 6 && assets.CharMeshes.ContainsKey("char_vest_ppih");
        bool isSkirt = a.Outfit is OutfitStyle.Sarong or OutfitStyle.Kebaya or OutfitStyle.WhiteDress or OutfitStyle.Ihram;
        bool longSleeves = a.Outfit is OutfitStyle.Jacket or OutfitStyle.Uniform or OutfitStyle.Batik or OutfitStyle.Kebaya or OutfitStyle.WhiteDress;

        // ---- Lower Body & Footwear ----
        if (!a.IsGhost)
        {
            if (isIhram)
            {
                // Seamless white Izar lower wrap + green Hajj waist pouch belt + authentic open-toe Ihram sandals!
                DrawPart("char_ihram_izar", S(w, h, w) * torsoRoot, pants, alpha);
                for (int side = -1; side <= 1; side += 2)
                {
                    float stepZ = MathF.Sin(ph + (side < 0 ? 0 : MathF.PI)) * 0.14f * moveWeight;
                    float stepY = MathF.Max(0, MathF.Cos(ph + (side < 0 ? 0 : MathF.PI))) * 0.05f * moveWeight;
                    var footM = S(w, h, h) * T(side * 0.098f * w, 0.095f * h + stepY, stepZ) * root;
                    DrawPart("char_sandal", footM, skin, alpha);
                }
            }
            else if (isMuslimahAbaya)
            {
                // Full-length modest flowing Muslimah Gamis/Abaya (covers torso + skirt seamlessly!) + shoes
                DrawPart("char_abaya_pilgrim", S(w * (1f + breathe), h, w * (1f + breathe)) * torsoRoot, shirt, alpha);
                for (int side = -1; side <= 1; side += 2)
                {
                    float stepZ = MathF.Sin(ph + (side < 0 ? 0 : MathF.PI)) * 0.12f * moveWeight;
                    float stepY = MathF.Max(0, MathF.Cos(ph + (side < 0 ? 0 : MathF.PI))) * 0.04f * moveWeight;
                    var footM = S(w, h, h) * T(side * 0.098f * w, 0.095f * h + stepY, stepZ) * root;
                    DrawPart("char_shoe", footM, shoeCol, alpha);
                }
            }
            else if (isSkirt)
            {
                DrawPart("char_skirt_sarong", S(w, h, w) * torsoRoot, pants, alpha);
                for (int side = -1; side <= 1; side += 2)
                {
                    float stepZ = MathF.Sin(ph + (side < 0 ? 0 : MathF.PI)) * 0.14f * moveWeight;
                    float stepY = MathF.Max(0, MathF.Cos(ph + (side < 0 ? 0 : MathF.PI))) * 0.05f * moveWeight;
                    var footM = S(w, h, h) * T(side * 0.098f * w, 0.095f * h + stepY, stepZ) * root;
                    DrawPart("char_shoe", footM, shoeCol, alpha);
                }
            }
            else
            {
                DrawPart("char_pelvis_pants", S(w, h, w) * torsoRoot, pants, alpha);
                for (int side = -1; side <= 1; side += 2)
                {
                    float legSwing = side < 0 ? swing : -swing;
                    float kneeBend = MathF.Max(0, MathF.Sin(ph + (side < 0 ? 0 : MathF.PI))) * 0.75f * speed;
                    Vector3 hipJoint = new(side * 0.102f * w, hipY, 0);
                    var thighRot = Matrix4x4.CreateRotationX(legSwing);
                    DrawPart("char_thigh", S(w, h, w) * thighRot * T(hipJoint) * root, pants, alpha);

                    Vector3 knee = hipJoint + Vector3.Transform(new Vector3(0, -thighLen, 0), thighRot);
                    var shinRot = Matrix4x4.CreateRotationX(legSwing + kneeBend);
                    DrawPart("char_shin", S(w, h, w) * shinRot * T(knee) * root, pants * 0.96f, alpha);

                    Vector3 ankle = knee + Vector3.Transform(new Vector3(0, -shinLen, 0), shinRot);
                    var footRot = Matrix4x4.CreateRotationX(MathF.Max(-0.2f, MathF.Min(0.2f, legSwing * 0.25f)));
                    DrawPart("char_shoe", S(w, h, h) * footRot * T(ankle) * root, shoeCol, alpha);
                }
            }
        }
        else
        {
            float ghostSway = MathF.Sin(time * 2.2f + seed) * 0.08f;
            Vector3 dressCol = a.Outfit == OutfitStyle.WhiteDress ? new Vector3(0.92f, 0.93f, 0.90f) * hlMul : pants;
            DrawPart("char_dress_kunti", S(w, h, w) * Matrix4x4.CreateRotationX(ghostSway) * torsoRoot, dressCol, alpha * 0.94f);
        }

        // ---- Sculpted Torso ----
        var torsoScale = S(w * (1f + breathe), h * (1f + breathe * 0.5f), w * (1f + breathe)) * torsoRoot;
        Vector3 torsoCol = a.IsGhost && a.Outfit == OutfitStyle.WhiteDress ? new Vector3(0.92f, 0.93f, 0.90f) * hlMul : shirt;

        if (isIhram)
        {
            if (isIdhtiba)
            {
                // Bare right shoulder (-X) with seamless white Rida swept diagonally over left shoulder (+X)!
                DrawPart("char_ihram_bare_torso", torsoScale, skin, alpha);
                DrawPart("char_ihram_rida_idhtiba", torsoScale, shirt, alpha);
            }
            else
            {
                DrawPart("char_ihram_torso_covered", torsoScale, shirt, alpha);
            }
        }
        else if (!isMuslimahAbaya)
        {
            string torsoMesh = a.Outfit switch
            {
                OutfitStyle.Jacket or OutfitStyle.Uniform or OutfitStyle.Batik => "char_torso_jacket",
                OutfitStyle.Kebaya => "char_torso_kebaya",
                _ => "char_torso_casual",
            };
            DrawPart(torsoMesh, torsoScale, torsoCol, alpha);
        }

        // Torso accessories: PPIH Field Vest, Apron, Ceremonial Sash, or Keris Pusaka at waist
        if (isPpihOfficer)
            DrawPart("char_vest_ppih", torsoScale, Vector3.One * hlMul, alpha);
        else if (a.Accessory == 6)
            DrawPart("char_acc_sash", S(w, h, w) * torsoRoot, accent, alpha);

        if (a.Accessory == 10)
            DrawPart("char_acc_keris", S(w, h, w) * torsoRoot, Vector3.One * hlMul, alpha);

        if (a.Outfit == OutfitStyle.Apron || a.Accessory == 3)
            DrawPart("char_acc_apron", S(w, h, w) * torsoRoot, new Vector3(0.94f, 0.94f, 0.91f) * hlMul, alpha);

        // ---- Articulated Arms & Sculpted Hands ----
        Vector3 forearmCol = longSleeves ? torsoCol * 0.97f : skin;
        float upperArmLen = 0.27f * h;
        float forearmLen = 0.24f * h;

        for (int side = -1; side <= 1; side += 2)
        {
            // side < 0 = RIGHT arm (-X), side > 0 = LEFT arm (+X)
            float pitch = side < 0 ? armRightPitch : armLeftPitch;
            float roll = side < 0 ? armRightRoll : armLeftRoll;
            if (a.IsGhost)
            {
                pitch = -0.35f + MathF.Sin(time * 2.4f + side) * 0.12f;
                roll = side * -0.14f;
            }
            Vector3 shoulder = new(side * 0.196f * w, 0.432f * h, 0.004f * w);
            var upperRot = Matrix4x4.CreateRotationX(pitch) * Matrix4x4.CreateRotationZ(roll);
            var upperXf = S(w, h, w) * upperRot * T(shoulder) * torsoRoot;

            if (isIdhtiba && side < 0)
            {
                // Bare right shoulder & upper arm during Tawaf (Idhtiba)!
                DrawPart("char_upper_arm_long", upperXf, skin, alpha);
            }
            else if (longSleeves)
            {
                DrawPart("char_upper_arm_long", upperXf, torsoCol, alpha);
            }
            else
            {
                DrawPart("char_upper_arm_short", upperXf, torsoCol, alpha);
                DrawPart("char_upper_arm_bare", upperXf, skin, alpha);
            }

            Vector3 elbow = shoulder + Vector3.Transform(new Vector3(0, -upperArmLen, 0), upperRot);
            float customElbow = side < 0 ? customElbowR : customElbowL;
            float elbowBend = customElbow != 0f ? customElbow : (-0.18f - speed * 0.35f);
            var foreRot = Matrix4x4.CreateRotationX(pitch + elbowBend) * Matrix4x4.CreateRotationZ(roll * 0.6f);
            DrawPart("char_forearm", S(w, h, w) * foreRot * T(elbow) * torsoRoot, isIhram ? skin : forearmCol, alpha);

            Vector3 wrist = elbow + Vector3.Transform(new Vector3(0, -forearmLen, 0), foreRot);
            string handKey = side < 0 ? "char_hand_l" : "char_hand_r";
            DrawPart(handKey, S(w, h, w) * foreRot * T(wrist) * torsoRoot, skin, alpha);

            if (side > 0 && a.Accessory == 1) // parking attendant whistle
                DrawPart("char_acc_whistle", S(h) * T(0, -0.07f * h, 0.03f * h) * foreRot * T(wrist) * torsoRoot, Vector3.One, alpha);
        }

        // ---- Sculpted Head, Expressive Face & Hair/Headwear ----
        float headTilt = body.Emote == Emotes.Think ? 0.22f : body.Emote == Emotes.Laugh ? -0.18f : MathF.Sin(time * 0.7f + seed) * 0.04f;
        float headPitch = -lean * 0.75f + extraHeadPitch + (body.Emote == Emotes.Laugh ? -0.22f : 0f);
        var headRoot = S(h * headSc) * Matrix4x4.CreateRotationZ(headTilt * 0.5f) * Matrix4x4.CreateRotationX(headPitch) * T(0, 0.675f * h, 0) * torsoRoot;

        DrawPart("char_head", headRoot, skin, alpha);

        // Neat dignified beard for elder male pilgrims & Ustaz guide
        bool maleWithBeard = !a.IsGhost && a.HairStyle is not (HairStyle.Hijab or HairStyle.Long or HairStyle.Bun)
            && (a.Body == BodyShape.Elder || (isIhram && a.Accent.Y > 0.45f && a.Accent.X < 0.25f));
        if (maleWithBeard)
            DrawPart("char_beard", headRoot, hair, alpha);

        float blink = ((int)(time * 10 + seed * 7) % 37) == 0 ? 0.14f : 1f;
        Vector3 eyeWhite = a.IsGhost ? new Vector3(0.98f, 0.18f, 0.14f) : new Vector3(0.98f, 0.98f, 0.97f);
        for (int side = -1; side <= 1; side += 2)
        {
            var eyeM = S(1f, blink, 1f) * T(side * 0.042f, 0.012f, 0.104f) * headRoot;
            DrawPart("char_eye", eyeM, eyeWhite, alpha);
            var pupM = S(1f, blink, 1f) * T(side * 0.041f, 0.011f, 0.114f) * headRoot;
            DrawPart("char_pupil", pupM, Vector3.One, alpha);

            float browTilt = side * (body.Emote == Emotes.Panic ? 0.30f : -0.05f);
            var browM = Matrix4x4.CreateRotationZ(browTilt) * T(side * 0.044f, 0.046f + browRaise, 0.112f) * headRoot;
            DrawPart("char_brow", browM, hair * 0.85f, alpha);
        }

        float mouthSy = 0.75f + mouthOpen * 1.45f;
        DrawPart("char_mouth", S(1f, mouthSy, 1f) * T(0, -0.050f, 0.112f) * headRoot, Vector3.One, alpha);

        // Hair / Indonesian & Pilgrimage Headwear
        switch (a.HairStyle)
        {
            case HairStyle.Short:
                DrawPart("char_hair_short", headRoot, hair, alpha);
                break;
            case HairStyle.Spiky:
                DrawPart("char_hair_spiky", headRoot, hair, alpha);
                break;
            case HairStyle.Long:
                DrawPart(a.IsGhost ? "char_hair_kunti" : "char_hair_long", headRoot, hair, alpha);
                break;
            case HairStyle.Bun:
                DrawPart("char_hair_bun", headRoot, hair, alpha);
                break;
            case HairStyle.Hijab:
                // Use soft flowing Khimar hijab for Muslimah pilgrimage attire, standard neat Hijab otherwise
                string hijabKey = isMuslimahAbaya && assets.CharMeshes.ContainsKey("char_hijab_khimar") ? "char_hijab_khimar" : "char_hair_hijab";
                DrawPart(hijabKey, headRoot, accent, alpha);
                break;
            case HairStyle.Peci:
                DrawPart("char_hair_peci", headRoot, hair, alpha);
                break;
            case HairStyle.Blangkon:
                DrawPart("char_hair_blangkon", headRoot, hair, alpha);
                break;
            case HairStyle.Bald:
                break;
        }

        // Head Accessories (Ojol Helmet, Glasses, Baseball Cap, Pendekar Ikat Kepala, Street Bandana+Shades)
        if (a.Accessory == 2)
            DrawPart("char_acc_helmet", headRoot, accent, alpha);
        if (a.Accessory == 4)
            DrawPart("char_acc_glasses", headRoot, Vector3.One, alpha);
        if (a.Accessory == 5)
            DrawPart("char_acc_cap", headRoot, accent, alpha);
        if (a.Accessory == 8)
            DrawPart("char_acc_ikat_kepala", headRoot, accent, alpha);
        if (a.Accessory == 9)
            DrawPart("char_acc_bandana", headRoot, accent, alpha);
    }

    /// <summary>Sculpted Nusantara Buto Ijo: towering emerald folklore guardian with golden jamang crown, tusks, dodot &amp; stomping walk.</summary>
    private void DrawButoIjo(in Appearance a, in CharacterBody body, in Transform t, float time, int seed, float highlight, float alpha)
    {
        float moveWeight = MathF.Min(1f, body.AnimSpeed01 * 3f);
        float stomp = MathF.Abs(MathF.Sin(body.AnimPhase)) * 0.14f * moveWeight;
        float sway = MathF.Sin(body.AnimPhase) * 0.08f * moveWeight;
        float breathe = MathF.Sin(time * 2.2f + seed) * 0.025f;
        bool roaring = body.Emote == Emotes.Laugh;
        bool calmed = body.Emote == Emotes.Shrug;
        float squashY = calmed ? 0.86f : 1f + breathe + (roaring ? 0.05f : 0f);
        float spreadXZ = calmed ? 1.07f : 1f - breathe * 0.4f;
        float pitch = roaring ? 0.14f : (calmed ? -0.06f : body.AnimSpeed01 * 0.08f);
        float shake = roaring ? MathF.Sin(time * 26f) * 0.04f : 0f;

        const float scale = 1.12f;
        var root = S(scale * spreadXZ, scale * squashY, scale * spreadXZ)
                   * Matrix4x4.CreateRotationZ(sway)
                   * Matrix4x4.CreateRotationX(pitch)
                   * Matrix4x4.CreateRotationY(body.Yaw)
                   * T(t.Position + new Vector3(shake, stomp, 0));

        Vector3 tint = Vector3.One * (1f + highlight * 0.25f);
        if (assets.CharMeshes.TryGetValue("char_buto_ijo", out var mesh))
        {
            Draw(mesh, root, tint, alpha);
            return;
        }
        DrawLegacyFallback(a, body, t, time, seed, highlight, alpha);
    }

    /// <summary>Sculpted Lelembut Hutan: ethereal floating jade forest spirit with mystical mask, mist ribbons &amp; leaf-firefly halo.</summary>
    private void DrawLelembut(in Appearance a, in CharacterBody body, in Transform t, float time, int seed, float highlight, float alpha)
    {
        float hover = 0.24f + MathF.Sin(time * 2.1f + seed) * 0.14f;
        float sway = MathF.Sin(time * 1.6f + seed) * 0.08f;
        float surge = body.Emote == Emotes.Laugh ? 0.24f : body.AnimSpeed01 * 0.16f;
        float pulse = 1f + MathF.Sin(time * 3.0f + seed) * 0.025f;

        var root = S(pulse, 1f / MathF.Sqrt(pulse), pulse)
                   * Matrix4x4.CreateRotationZ(sway)
                   * Matrix4x4.CreateRotationX(surge)
                   * Matrix4x4.CreateRotationY(body.Yaw)
                   * T(t.Position + new Vector3(0, hover, 0));

        Vector3 tint = Vector3.One * (1f + highlight * 0.25f);
        if (assets.CharMeshes.TryGetValue("char_lelembut", out var mesh))
        {
            Draw(mesh, root, tint, alpha * 0.95f);
            return;
        }
        DrawPocong(a, body, t, time, seed, highlight, alpha);
    }

    /// <summary>Sculpted Indonesian Pocong: full shrouded figure with cloth folds, rope ties, topknot &amp; gaunt face, hopping smoothly.</summary>
    private void DrawPocong(in Appearance a, in CharacterBody body, in Transform t, float time, int seed, float highlight, float alpha)
    {
        float hopWave = MathF.Sin(body.AnimPhase * 1.15f);
        float hop = MathF.Abs(hopWave) * 0.42f * MathF.Min(1f, body.AnimSpeed01 * 3f + 0.22f);
        float squash = 1f - hop * 0.14f + MathF.Sin(time * 2.5f + seed) * 0.015f;
        float invSq = 1f / MathF.Sqrt(MathF.Max(0.75f, squash));
        float leanFwd = hop * 0.28f;

        var root = S(invSq, squash, invSq)
                   * Matrix4x4.CreateRotationX(leanFwd)
                   * Matrix4x4.CreateRotationY(body.Yaw)
                   * T(t.Position + new Vector3(0, hop, 0));

        Vector3 tint = Vector3.One * (1f + highlight * 0.25f);
        if (assets.CharMeshes.TryGetValue("char_pocong", out var pocMesh))
        {
            Draw(pocMesh, root, tint, alpha);
            return;
        }
        Vector3 cloth = new(0.93f, 0.92f, 0.88f);
        Draw(assets.UnitCapsule, S(0.62f, 1.9f, 0.55f) * T(0, 0.95f, 0) * root, cloth, alpha);
    }

    /// <summary>Draws a full-textured, skeletally animated Rodin 3D GLB character when available for this archetype.</summary>
    private bool TryDrawRodin(in Appearance a, in CharacterBody body, in Transform t, float time, int seed, float highlight, float alpha)
    {
        if (assets.RodinChars.Count == 0) return false;
        string? key = ResolveRodinKey(a);
        if (key is null || !assets.RodinChars.TryGetValue(key, out var rc)) return false;

        // Pick best matching baked skeletal animation clip (Idle / Walk / Run / Cheer / Pray)
        int animIdx = rc.IdleAnim;
        float speed = body.AnimSpeed01;
        if (body.Emote is Emotes.Pray or Emotes.Istilam && rc.PrayAnim >= 0) animIdx = rc.PrayAnim;
        else if (body.Emote is Emotes.Wave or Emotes.Cheer or Emotes.Laugh or Emotes.Panic && rc.CheerAnim >= 0) animIdx = rc.CheerAnim;
        else if (speed > 0.65f && rc.RunAnim >= 0) animIdx = rc.RunAnim;
        else if (speed > 0.08f && rc.WalkAnim >= 0) animIdx = rc.WalkAnim;

        if (animIdx >= 0 && animIdx < rc.AnimCount)
        {
            int fc = Math.Max(1, rc.Anims[animIdx].FrameCount);
            float cycle = (animIdx == rc.WalkAnim || animIdx == rc.RunAnim)
                ? (body.AnimPhase / MathF.Tau)
                : (time * (animIdx == rc.CheerAnim ? 1.3f : 0.45f) + seed * 0.17f);
            cycle -= MathF.Floor(cycle);
            int frame = Math.Clamp((int)(cycle * fc), 0, fc - 1);
            if (rc.LastAnim != animIdx || rc.LastFrame != frame)
            {
                Raylib.UpdateModelAnimation(rc.Model, rc.Anims[animIdx], frame);
                rc.LastAnim = animIdx;
                rc.LastFrame = frame;
            }
        }

        // Body-shape & folklore proportional scaling (skip double-scaling pre-sized Rodin models!)
        bool preSized = key is "rodin_buto_ijo" or "rodin_bocah" or "rodin_pocong" or "rodin_lelembut" or "rodin_kuntilanak" or "rodin_bang_jago" or "rodin_pak_rt" or "rodin_empu_blangkon" or "rodin_hansip";
        float h = preSized ? 1.0f : a.Body switch { BodyShape.Child => 0.78f, BodyShape.Tall => 1.07f, BodyShape.Elder => 0.95f, _ => 1.0f };
        float w = preSized ? 1.0f : a.Body switch { BodyShape.Stout => 1.12f, BodyShape.Slim => 0.93f, BodyShape.Child => 0.88f, _ => 1.0f };
        float hover = a.IsGhost && a.Outfit != OutfitStyle.Shroud ? (0.28f + MathF.Sin(time * 2.0f + seed) * 0.12f) : 0f;
        float hop = a.IsGhost && a.Outfit == OutfitStyle.Shroud ? MathF.Abs(MathF.Sin(body.AnimPhase * 1.15f)) * 0.34f * MathF.Min(1f, speed * 3f + 0.22f) : 0f;

        var root = S(w, h, w) * Matrix4x4.CreateRotationY(body.Yaw) * T(t.Position + new Vector3(0, hover + hop, 0));
        float hlMul = 1f + highlight * 0.25f;
        var tint = new Color(
            (byte)Math.Clamp(hlMul * 255, 0, 255),
            (byte)Math.Clamp(hlMul * 255, 0, 255),
            (byte)Math.Clamp(hlMul * 255, 0, 255),
            (byte)Math.Clamp(alpha * 255, 0, 255));

        var mMat = Matrix4x4.Transpose(root);
        for (int mi = 0; mi < rc.Model.MeshCount; mi++)
        {
            int matIdx = rc.Model.MeshMaterial[mi];
            var mat = rc.Model.Materials[matIdx];
            mat.Maps[(int)MaterialMapIndex.Albedo].Color = tint;
            Raylib.DrawMesh(rc.Model.Meshes[mi], mat, mMat);
        }

        // Attach wearable Keris Pusaka at waist for Nusantara hero & Empu Sora
        if (a.Accessory == 10 && key is "rodin_player" or "rodin_empu_blangkon")
            DrawPart("char_acc_keris", S(w, h, w) * T(0, 0.90f * h, 0) * Matrix4x4.CreateRotationY(body.Yaw) * T(t.Position), Vector3.One * hlMul, alpha);
        // Attach Pendekar headband only if dedicated rodin_pendekar isn't loaded
        if (a.Accessory == 8 && key == "rodin_player")
            DrawPart("char_acc_ikat_kepala", S(h * 1.08f) * T(0, 1.54f * h, 0) * Matrix4x4.CreateRotationY(body.Yaw) * T(t.Position), a.Accent * hlMul, alpha);
        return true;
    }

    private string? ResolveRodinKey(in Appearance a)
    {
        if (a.Outfit == OutfitStyle.ButoIjo) return Has("rodin_buto_ijo");
        if (a.Outfit == OutfitStyle.Spirit) return Has("rodin_lelembut");
        if (a.IsGhost && a.Outfit == OutfitStyle.Shroud) return Has("rodin_pocong");
        if (a.IsGhost && a.Outfit == OutfitStyle.WhiteDress) return Has("rodin_kuntilanak");
        if (a.Outfit == OutfitStyle.Ihram) return Has("rodin_jamaah_ihram");
        if (!a.IsGhost && a.Outfit == OutfitStyle.WhiteDress) return Has("rodin_jamaah_muslimah");
        if (a.Outfit == OutfitStyle.Uniform && a.Accessory == 6) return Has("rodin_ppih");
        if (a.Outfit == OutfitStyle.Uniform && a.HairStyle == HairStyle.Hijab) return Has("rodin_ranger_f") ?? Has("rodin_companion_f");
        if (a.Accessory == 9) return Has("rodin_bang_jago");
        if (a.Accessory == 8) return Has("rodin_pendekar") ?? Has("rodin_player");
        if (a.HairStyle == HairStyle.Blangkon) return Has("rodin_empu_blangkon");
        if (a.Body == BodyShape.Child) return Has("rodin_bocah");
        if (a.Outfit == OutfitStyle.Apron || a.Accessory == 3) return Has("rodin_abang_bakso");
        if (a.Outfit == OutfitStyle.Uniform) return Has("rodin_hansip");
        if (a.HairStyle == HairStyle.Peci && a.Outfit == OutfitStyle.Batik) return Has("rodin_pak_rt");
        if (a.Outfit is OutfitStyle.Kebaya or OutfitStyle.Sarong && a.HairStyle is HairStyle.Bun or HairStyle.Hijab) return Has("rodin_ibu_kebaya") ?? Has("rodin_companion_f");
        if (a.HairStyle is HairStyle.Hijab or HairStyle.Long or HairStyle.Bun) return Has("rodin_companion_f");
        // Player default look (bright golden jacket + spiky hair!)
        if (a.Outfit == OutfitStyle.Jacket && a.HairStyle == HairStyle.Spiky && a.Body == BodyShape.Average) return Has("rodin_player");
        return Has("rodin_companion_m");

        string? Has(string k) => assets.RodinChars.ContainsKey(k) ? k : null;
    }

    private void DrawLegacyFallback(in Appearance a, in CharacterBody body, in Transform t, float time, int seed, float highlight, float alpha)
    {
        var root = Matrix4x4.CreateRotationY(body.Yaw) * T(t.Position);
        Draw(assets.UnitCapsule, S(0.45f, 1.2f, 0.35f) * T(0, 0.9f, 0) * root, a.Shirt * (1f + highlight * 0.25f), alpha);
        Draw(assets.UnitSphere, S(0.36f, 0.38f, 0.36f) * T(0, 1.62f, 0) * root, a.Skin, alpha);
    }
}
