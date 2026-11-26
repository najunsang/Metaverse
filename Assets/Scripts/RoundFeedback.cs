using System;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

internal sealed class RoundFeedback : IDisposable
{
    private const float PickupDuration = 1.15f;
    private const float PickupWidth = 112f;
    private static readonly Color LockedGateColor = new Color(1f, 0.62f, 0.28f);
    private static readonly Color OpenGateColor = new Color(0.30f, 1f, 0.78f);

    private readonly GameObject effects;
    private readonly AudioSource player;
    private readonly AudioClip pickupClip;
    private readonly AudioClip unlockClip;
    private readonly AudioClip successClip;
    private readonly AudioClip timeExpiredClip;
    private readonly Light gateLight;
    private readonly Light ruinLight;
    private readonly VisualElement layer;
    private readonly Label pickupLabel;

    private Vector3 pickupPosition;
    private float pickupStartedAt = float.NegativeInfinity;
    private bool gateUnlocked;

    internal RoundFeedback(Transform owner, VisualElement root, Transform gate)
    {
        effects = new GameObject("Round Feedback");
        effects.transform.SetParent(owner, false);
        player = effects.AddComponent<AudioSource>();
        player.playOnAwake = false;
        player.spatialBlend = 0f;
        player.volume = 0.65f;

        pickupClip = CreateChime("Treasure pickup", 0.10f, 659.25f, 987.77f);
        unlockClip = CreateChime("Gate unlock", 0.15f, 220f, 329.63f, 523.25f);
        successClip = CreateChime("Round success", 0.17f, 392f, 523.25f, 659.25f, 784f);
        timeExpiredClip = CreateChime("Time expired", 0.16f, 329.63f, 261.63f, 196f);

        if (gate != null)
        {
            Vector3 gateTop = gate.position + Vector3.up * 0.55f;
            gateLight = CreateLight("Cave gate light", gateTop - gate.forward, LockedGateColor, 4.5f, 1.7f);
            ruinLight = CreateLight("Ruins light", gateTop + gate.forward * 2.2f, new Color(1f, 0.83f, 0.48f), 4.5f, 2.1f);
            ruinLight.enabled = false;
        }

        layer = new VisualElement { pickingMode = PickingMode.Ignore };
        layer.style.position = Position.Absolute;
        layer.style.top = 0;
        layer.style.right = 0;
        layer.style.bottom = 0;
        layer.style.left = 0;

        pickupLabel = new Label { pickingMode = PickingMode.Ignore };
        pickupLabel.style.position = Position.Absolute;
        pickupLabel.style.width = PickupWidth;
        pickupLabel.style.fontSize = 21;
        pickupLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        pickupLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        pickupLabel.style.paddingTop = 4;
        pickupLabel.style.paddingBottom = 4;
        pickupLabel.style.backgroundColor = new Color(0.03f, 0.05f, 0.06f, 0.85f);
        pickupLabel.style.display = DisplayStyle.None;
        layer.Add(pickupLabel);
        root.Add(layer);
    }

    internal void ShowPickup(Vector3 position, int points, bool rare)
    {
        pickupPosition = position;
        pickupStartedAt = Time.unscaledTime;
        pickupLabel.text = $"+{points}";
        pickupLabel.style.color = rare ? new Color(0.62f, 0.81f, 1f) : new Color(1f, 0.84f, 0.48f);
        player.PlayOneShot(pickupClip);
    }

    internal void UpdatePickup()
    {
        float elapsed = Time.unscaledTime - pickupStartedAt;
        if (elapsed >= PickupDuration || layer.panel == null)
        {
            pickupLabel.style.display = DisplayStyle.None;
            return;
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            pickupLabel.style.display = DisplayStyle.None;
            return;
        }

        Vector3 worldPosition = pickupPosition + Vector3.up * (elapsed * 0.55f);
        Vector3 viewport = camera.WorldToViewportPoint(worldPosition);
        if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
        {
            pickupLabel.style.display = DisplayStyle.None;
            return;
        }

        Vector2 position = RuntimePanelUtils.CameraTransformWorldToPanel(layer.panel, worldPosition, camera);
        pickupLabel.style.left = position.x - PickupWidth / 2f;
        pickupLabel.style.top = position.y - 16f;
        pickupLabel.style.opacity = Mathf.Clamp01((PickupDuration - elapsed) / 0.35f);
        pickupLabel.style.display = DisplayStyle.Flex;
    }

    internal void SetGateUnlocked(bool unlocked)
    {
        if (gateUnlocked == unlocked)
        {
            return;
        }

        gateUnlocked = unlocked;
        if (gateLight != null)
        {
            gateLight.color = unlocked ? OpenGateColor : LockedGateColor;
            gateLight.intensity = unlocked ? 2.1f : 1.7f;
        }

        if (ruinLight != null)
        {
            ruinLight.enabled = unlocked;
        }

        if (unlocked)
        {
            player.PlayOneShot(unlockClip);
        }
    }

    internal void ShowResult(bool success)
    {
        HidePickup();
        player.Stop();
        player.PlayOneShot(success ? successClip : timeExpiredClip);
    }

    internal void ResetRound()
    {
        HidePickup();
        SetGateUnlocked(false);
        if (player.isPlaying)
        {
            player.Stop();
        }
    }

    public void Dispose()
    {
        layer.RemoveFromHierarchy();
        if (player != null)
        {
            player.Stop();
        }

        Object.Destroy(effects);
        Object.Destroy(pickupClip);
        Object.Destroy(unlockClip);
        Object.Destroy(successClip);
        Object.Destroy(timeExpiredClip);
    }

    private void HidePickup()
    {
        pickupStartedAt = float.NegativeInfinity;
        pickupLabel.style.display = DisplayStyle.None;
    }

    private Light CreateLight(string name, Vector3 position, Color color, float range, float intensity)
    {
        var lightObject = new GameObject(name);
        lightObject.transform.SetParent(effects.transform, false);
        lightObject.transform.position = position;
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        return light;
    }

    private static AudioClip CreateChime(string name, float noteSeconds, params float[] frequencies)
    {
        const int sampleRate = 22050;
        int samplesPerNote = Mathf.RoundToInt(noteSeconds * sampleRate);
        var samples = new float[samplesPerNote * frequencies.Length];
        for (int note = 0; note < frequencies.Length; note++)
        {
            float anglePerSample = 2f * Mathf.PI * frequencies[note] / sampleRate;
            for (int sample = 0; sample < samplesPerNote; sample++)
            {
                float progress = (float)sample / (samplesPerNote - 1);
                float attack = Mathf.Min(sample / (sampleRate * 0.012f), 1f);
                float decay = 1f - progress;
                float angle = anglePerSample * sample;
                samples[note * samplesPerNote + sample] =
                    attack * decay * decay * (0.24f * Mathf.Sin(angle) + 0.04f * Mathf.Sin(2f * angle));
            }
        }

        AudioClip clip = AudioClip.Create(name, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
