using Photon.Pun;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PhotonView), typeof(Player), typeof(CharacterController))]
public class PunPlayerAvatar : MonoBehaviourPun, IPunInstantiateMagicCallback, IPunObservable
{
    private enum Locomotion : byte
    {
        Idle,
        Walk,
        Run
    }

    [SerializeField] private Transform visual;
    [SerializeField] private Animator locomotionAnimator;

    private static readonly int LocomotionParameterId = Animator.StringToHash("Locomotion");

    private Player movement;
    private CharacterController controller;
    private Vector3 visualRestPosition;
    private Locomotion remoteLocomotion;

    public bool IsLocallyOwned =>
        photonView.IsMine &&
        PhotonNetwork.LocalPlayer != null &&
        photonView.OwnerActorNr == PhotonNetwork.LocalPlayer.ActorNumber;

    private void Awake()
    {
        movement = GetComponent<Player>();
        controller = GetComponent<CharacterController>();
        movement.enabled = false;
        controller.enabled = false;

        if (visual != null)
        {
            visualRestPosition = visual.localPosition;
        }
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        controller.enabled = IsLocallyOwned;
    }

    private void LateUpdate()
    {
        if (visual == null)
        {
            return;
        }

        Locomotion locomotion = IsLocallyOwned ? ReadLocalLocomotion() : remoteLocomotion;
        if (locomotionAnimator != null && locomotionAnimator.isActiveAndEnabled &&
            locomotionAnimator.runtimeAnimatorController != null &&
            locomotionAnimator.avatar != null && locomotionAnimator.avatar.isValid &&
            locomotionAnimator.avatar.isHuman)
        {
            visual.localPosition = visualRestPosition;
            locomotionAnimator.SetInteger(LocomotionParameterId, (int)locomotion);
            return;
        }
        if (locomotion == Locomotion.Idle)
        {
            visual.localPosition = visualRestPosition;
            return;
        }

        bool running = locomotion == Locomotion.Run;
        float amplitude = running ? 0.10f : 0.05f;
        double cycles = PhotonNetwork.Time * (running ? 3.0 : 2.0);
        float angle = (float)(cycles % 1.0) * 2f * Mathf.PI;
        float lift = (0.5f - 0.5f * Mathf.Cos(angle)) * amplitude;

        visual.localPosition = visualRestPosition + Vector3.up * lift;
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext((byte)ReadLocalLocomotion());
            return;
        }

        remoteLocomotion = (Locomotion)(byte)stream.ReceiveNext();
    }

    private Locomotion ReadLocalLocomotion()
    {
        if (!movement.isActiveAndEnabled || !controller.enabled)
        {
            return Locomotion.Idle;
        }

        Vector3 velocity = controller.velocity;
        velocity.y = 0f;

        if (velocity.sqrMagnitude < 0.01f)
        {
            return Locomotion.Idle;
        }

        return movement.IsSprinting ? Locomotion.Run : Locomotion.Walk;
    }
}