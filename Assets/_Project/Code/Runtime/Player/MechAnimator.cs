using UnityEngine;
using Photon.Pun;
using Overpower.Arena;
using Overpower.Data;
using Overpower.Weapons;

// After PhotonAnimatorView (default order 0): on a remote copy its Update writes the streamed shoot bool, and the pose held after a shot
// this client saw must win over a stale value in the same frame.
[DefaultExecutionOrder(100)]
public class MechAnimator : MonoBehaviourPun
{
    private static readonly int RunParam = Animator.StringToHash("run");
    private static readonly int IdleParam = Animator.StringToHash("idle");
    private static readonly int ShootParam = Animator.StringToHash("shoot");
    // Local only: PhotonAnimatorView must not list it, each client works it out from the shot it saw.
    private static readonly int ShootSpeedParam = Animator.StringToHash("shootSpeed");
    private static readonly int ShootState = Animator.StringToHash("Shoot_SingleShot_AR");

    private Animator anim;
    public WeaponFiring weaponFiring;
    private PlayerInputRouter input;
    private PlayerLifecycle lifecycle;
    private PlayerStatusEffects statusEffects;
    private PhotonView photonView;
    private float lastShotSeen = float.NegativeInfinity;
    private float shotPoseSeconds;
    private float shootSpeed = 1f;
    private bool sprayHeld;

    // A spray's pulses arrive a fire interval apart, later on a remote copy: its pose holds this many intervals so a held spray never
    // drops out of it between two pulses.
    private const float SprayPoseIntervals = 2f;

    [SerializeField, Tooltip("Where the shortest shoot pose after a shot and the shoot motion's speed-up and blend come from: " +
             "Assets/_Project/Design/Settings/GameplayConfig.asset. Left empty, a shot holds the shoot pose only for the length of the " +
             "shoot motion, and a fast gun's motion is not sped up.")]
    private GameplayConfig gameplayConfig;

    [SerializeField, Tooltip("The clip the Shoot state plays; its length sets how much a fast gun speeds the shoot motion up.")]
    private AnimationClip shootClip;

    void Awake()
    {
        anim = GetComponent<Animator>();
        // In the parent, not on this object: this script lives on the character mesh child, while WeaponFiring
        // sits on the player root with PlayerAim, PlayerOverheat and the input router it needs.
        weaponFiring = GetComponentInParent<WeaponFiring>();
        input = GetComponentInParent<PlayerInputRouter>();
        lifecycle = GetComponentInParent<PlayerLifecycle>();
        statusEffects = GetComponentInParent<PlayerStatusEffects>();
        photonView = GetComponent<PhotonView>();

        if (gameplayConfig == null)
            Debug.LogError($"[MechAnimator] {name}: GameplayConfig is not assigned - the shoot pose has no minimum and a fast gun's motion is not sped up.");
    }

    void OnEnable()
    {
        if (weaponFiring != null)
            weaponFiring.ShotShown += OnShotShown;
    }

    void OnDisable()
    {
        if (weaponFiring != null)
            weaponFiring.ShotShown -= OnShotShown;
    }

    void Update()
    {
        // The owner works the bools out; remote copies play the ones PhotonAnimatorView streams in.
        if (photonView.IsMine)
            ApplyParams();
        else
            HoldRemoteShotPose();
        HoldSprayPose();
    }

    private void ApplyParams()
    {
        // The held trigger is not read on purpose: a gun that cannot fire yet stays lowered.
        Vector2 move = input != null ? input.MoveAxis : Vector2.zero;
        // A beam still following its shooter's aim has not left the gun: the recoil belongs to the beam, not to the click.
        float sinceShot = weaponFiring == null || weaponFiring.BeamWindingUp
            ? float.PositiveInfinity
            : Time.time - Mathf.Max(weaponFiring.LastShotTime, weaponFiring.LastReleaseTime);

        MechAnimParams p = MechAnimParams.For(move, MayShowShot(), sinceShot, shotPoseSeconds);
        anim.SetBool(RunParam, p.Run);
        anim.SetBool(IdleParam, p.Idle);
        anim.SetBool(ShootParam, p.Shoot);
    }

    // The owner's pose and a remote copy's held pose ask the same gate, so a stun or death cuts the pose on every screen.
    private bool MayShowShot() => MechAnimParams.MayShowShot(lifecycle == null || lifecycle.IsAlive,
                                                             weaponFiring != null && weaponFiring.enabled,
                                                             statusEffects != null && statusEffects.ShowsStunned);

    // The shot's RPC usually lands before the streamed shoot bool; without this the restarted motion blends straight back out.
    private void HoldRemoteShotPose()
    {
        if (!MayShowShot())
            anim.SetBool(ShootParam, false);
        else if (ShootMotion.HoldsPose(Time.time - lastShotSeen, shotPoseSeconds))
            anim.SetBool(ShootParam, true);
    }

    // While a spray runs the Shoot motion plays up to the drawn-back point and stops there; once the spray ends it plays on.
    private void HoldSprayPose()
    {
        if (!sprayHeld)
            return;
        if (!ShootMotion.HoldsPose(Time.time - lastShotSeen, shotPoseSeconds))
        {
            sprayHeld = false;
            anim.SetFloat(ShootSpeedParam, shootSpeed);
            return;
        }
        AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash == ShootState)
        {
            float holdAt = gameplayConfig != null ? gameplayConfig.SprayRecoilHoldAt : 1f;
            anim.SetFloat(ShootSpeedParam, ShootMotion.SprayHoldSpeed(state.normalizedTime, holdAt, shootSpeed));
        }
    }

    private void OnShotShown(float fireIntervalSeconds)
    {
        bool sprays = weaponFiring != null && weaponFiring.Weapon != null && weaponFiring.Weapon.SprayConeDegrees > 0f;
        float sinceLast = Time.time - lastShotSeen;
        float lastPose = shotPoseSeconds;
        lastShotSeen = Time.time;
        float clipSeconds = shootClip != null ? shootClip.length : 0f;
        float maxSpeed = gameplayConfig != null ? gameplayConfig.ShootMotionMaxSpeed : 1f;
        float blend = gameplayConfig != null ? gameplayConfig.ShootMotionBlendSeconds : 0f;
        float minimumPose = gameplayConfig != null ? gameplayConfig.ShootPoseMinimumSeconds : 0f;
        shootSpeed = ShootMotion.Speed(clipSeconds, fireIntervalSeconds, maxSpeed);
        shotPoseSeconds = ShootMotion.HoldSeconds(clipSeconds, shootSpeed, minimumPose);
        sprayHeld = sprays;
        if (sprays)
            shotPoseSeconds = Mathf.Max(shotPoseSeconds, fireIntervalSeconds * SprayPoseIntervals);
        if (!ShootMotion.RestartsMotion(sprays, sinceLast, lastPose))
            return;

        anim.SetFloat(ShootSpeedParam, shootSpeed);
        anim.CrossFadeInFixedTime(ShootState, blend, 0, 0f);
    }
}
