using UnityEngine;

public class ShowerSeatSwap : MonoBehaviour
{
    [Header("Characters")]
    public Transform character;
    public Transform poseSource;

    [Header("Hair")]
    public Transform headBone;
    public MeshPrefabDistributorJob hairDistributor;

    private Transform[] bones;
    private Transform[] sourceBones;

    private Vector3[] startPositions;
    private Quaternion[] startRotations;
    private Vector3[] startScales;
    private Vector3 startRootPosition;
    private Quaternion startRootRotation;

    private Animator animator;
    private bool inShower;
    private bool ready;

    private void Awake()
    {
        if (character == null || poseSource == null)
        {
            Debug.LogError("[ShowerSeatSwap] Character or Pose Source is not assigned", this);
            return;
        }

        //Both characters are copies of each other, so their bones are in the same order
        bones = character.GetComponentsInChildren<Transform>(true);
        sourceBones = poseSource.GetComponentsInChildren<Transform>(true);

        if (bones.Length != sourceBones.Length)
        {
            Debug.LogError("[ShowerSeatSwap] The characters have a different number of bones: " + bones.Length + " and " + sourceBones.Length, this);
            return;
        }

        //Start at 1, index 0 is the root object itself and the two roots are named differently on purpose
        for (int i = 1; i < bones.Length; i++)
        {
            if (bones[i].name != sourceBones[i].name)
            {
                Debug.LogError("[ShowerSeatSwap] Bone " + i + " is called " + bones[i].name + " on one character and " + sourceBones[i].name + " on the other", this);
                return;
            }
        }

        animator = character.GetComponentInChildren<Animator>(true);

        //Find the head bone on its own if it was not assigned
        if (headBone == null && animator != null && animator.isHuman)
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);

        if (hairDistributor != null && headBone == null)
            Debug.LogWarning("[ShowerSeatSwap] No head bone assigned, the hair will not follow the head", this);

        //Remember where everything is now
        startPositions = new Vector3[bones.Length];
        startRotations = new Quaternion[bones.Length];
        startScales = new Vector3[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            startPositions[i] = bones[i].localPosition;
            startRotations[i] = bones[i].localRotation;
            startScales[i] = bones[i].localScale;
        }
        startRootPosition = character.position;
        startRootRotation = character.rotation;

        poseSource.gameObject.SetActive(false);

        ready = true;
    }

    //Hook this to the On Pressed event of the orange button in the shower
    public void Toggle()
    {
        if (inShower) ReturnToStart();
        else MoveToShower();
    }

    //Puts the character on the shower chair with the pose of the copy
    public void MoveToShower()
    {
        //Nobody to wash if the client was not accepted yet
        if (!ready || inShower || !character.gameObject.activeInHierarchy) return;
        inShower = true;
        ApplyPose(true);
    }

    //Puts the character back on the green chair, the ClientGenerator calls this for every new client
    public void ReturnToStart()
    {
        if (!ready || !inShower) return;
        inShower = false;
        ApplyPose(false);
    }

    private void ApplyPose(bool toShower)
    {
        bool moveHair = hairDistributor != null && headBone != null;

        //Remember the shape of the hair and let the head bone carry the strands
        if (moveHair)
        {
            foreach (HairStrandJob strand in hairDistributor.Strands)
            {
                if (strand == null) continue;
                strand.SaveLocalShape();
                strand.transform.SetParent(headBone, true);
            }
        }

        //An Animator would overwrite the copied pose every frame
        if (toShower && animator != null) animator.enabled = false;

        if (toShower)
        {
            character.SetPositionAndRotation(poseSource.position, poseSource.rotation);
            for (int i = 1; i < bones.Length; i++)
            {
                bones[i].localPosition = sourceBones[i].localPosition;
                bones[i].localRotation = sourceBones[i].localRotation;
                bones[i].localScale = sourceBones[i].localScale;
            }
        }
        else
        {
            character.SetPositionAndRotation(startRootPosition, startRootRotation);
            for (int i = 1; i < bones.Length; i++)
            {
                bones[i].localPosition = startPositions[i];
                bones[i].localRotation = startRotations[i];
                bones[i].localScale = startScales[i];
            }
        }

        if (!toShower && animator != null) animator.enabled = true;

        //Put the hair back in the same shape on the new position of the head
        if (moveHair)
        {
            foreach (HairStrandJob strand in hairDistributor.Strands)
            {
                if (strand != null) strand.RestoreLocalShape();
            }
        }
    }
}