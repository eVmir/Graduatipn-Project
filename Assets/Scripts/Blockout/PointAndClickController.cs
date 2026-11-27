using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Point-and-click movement and interaction for the factory.
/// Left-click a walkable surface to move; click an interactable to approach it
/// and use it. Right-click cancels the current command.
/// </summary>
public sealed class PointAndClickController : MonoBehaviour
{
    [SerializeField] private Camera sceneCamera;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private LayerMask clickMask = Physics.DefaultRaycastLayers;
    [SerializeField, Min(10f)] private float maxRayDistance = 250f;
    [SerializeField, Min(0.1f)] private float interactionRange = 1.35f;
    [SerializeField, Min(0.1f)] private float navMeshSampleDistance = 2.5f;

    private BlockoutInteractable pendingInteraction;
    private bool pendingMove;
    private bool manualMotion;
    private bool traversingLink;
    private bool cancelAfterLink;
    private Coroutine linkTraversal;
    private Vector3 manualDestination;
    private Vector3 moveDestination;
    private ClickDestinationIndicator destinationIndicator;

    private void Awake()
    {
        if (sceneCamera == null) sceneCamera = Camera.main;
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        destinationIndicator = GetComponent<ClickDestinationIndicator>();
        if (destinationIndicator == null)
            destinationIndicator = gameObject.AddComponent<ClickDestinationIndicator>();
        if (agent != null) agent.autoTraverseOffMeshLink = false;
    }

    private void Update()
    {
        if (!traversingLink && agent != null && agent.isActiveAndEnabled &&
            agent.isOnOffMeshLink)
            linkTraversal = StartCoroutine(TraverseOffMeshLink());

        if (traversingLink) return;

        FactoryGame factoryGame = FactoryGame.Instance;
        if ((factoryGame != null && factoryGame.PanelOpen) || QuestStorySystem.PanelOpen ||
            FactoryAdventureSystem.PanelOpen || FactoryAdventureSystem.PointerOverInventory) return;
        bool rightClick = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
        bool leftClick = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#if ENABLE_LEGACY_INPUT_MANAGER
        rightClick |= Input.GetMouseButtonDown(1);
        leftClick |= Input.GetMouseButtonDown(0);
#endif

        if (rightClick && (factoryGame == null || !factoryGame.RightHoldActive))
        {
            CancelCommand();
        }
        else if (leftClick)
        {
            HandleClick();
        }

        if (manualMotion && (pendingMove || pendingInteraction != null))
            AdvanceManualMotion();

        if (pendingInteraction != null)
            CompleteInteractionIfClose();
        else if (pendingMove)
            CompleteMoveIfClose();
    }

    private void HandleClick()
    {
        if (sceneCamera == null || agent == null)
            return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

#if ENABLE_LEGACY_INPUT_MANAGER
        Vector2 pointerPosition = Input.mousePosition;
#else
        Vector2 pointerPosition = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : Vector2.zero;
#endif
        Ray ray = sceneCamera.ScreenPointToRay(pointerPosition);
        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            maxRayDistance,
            clickMask,
            QueryTriggerInteraction.Collide);

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hitCollider = hits[i].collider;
            if (hitCollider == null) continue;

            BlockoutInteractable interactable = hitCollider.GetComponentInParent<BlockoutInteractable>();
            if (interactable != null)
            {
                MoveToInteractable(interactable);
                return;
            }

            if (hitCollider.GetComponentInParent<BlockoutWalkable>() != null)
            {
                MoveToPoint(hits[i].point);
                return;
            }

            // Ignore unrelated trigger volumes, but don't click through solid props or walls.
            if (hitCollider.isTrigger) continue;

            // If a floor collider lost its BlockoutWalkable marker, resolve the hit
            // back onto the room's ground plane instead of silently rejecting it.
            if (TryResolveGroundPoint(hits[i].point, out Vector3 fallbackPoint))
            {
                MoveToPoint(fallbackPoint);
                return;
            }

            return;
        }

        // Illustrated floor art may not have a collider. Project that click onto
        // the physical ground plane so the painted floor remains clickable.
        Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
        if (groundPlane.Raycast(ray, out float distance) &&
            TryResolveGroundPoint(ray.GetPoint(distance), out Vector3 groundPoint))
        {
            MoveToPoint(groundPoint);
            return;
        }

    }

    private bool TryResolveGroundPoint(Vector3 candidate, out Vector3 point)
    {
        point = candidate;
        if (candidate.x < -31.5f || candidate.x > 20.2f ||
            candidate.z < -10f || candidate.z > 8.6f)
            return false;

        Vector3 groundCandidate = new Vector3(candidate.x, 0.02f, candidate.z);
        if (agent != null && NavMesh.SamplePosition(
                groundCandidate, out NavMeshHit navHit, navMeshSampleDistance, agent.areaMask))
        {
            point = navHit.position;
            return true;
        }

        point = groundCandidate;
        return true;
    }

    private void MoveToPoint(Vector3 point)
    {
        pendingInteraction = null;
        pendingMove = false;

        if (!TrySetDestination(point, out Vector3 destination)) return;

        moveDestination = destination;
        pendingMove = true;
        destinationIndicator?.ShowAt(point);
    }

    private void MoveToInteractable(BlockoutInteractable interactable)
    {
        if (interactable == null) return;

        Vector3 requestedPoint = interactable.approachPoint != null
            ? interactable.approachPoint.position
            : interactable.transform.position;

        pendingInteraction = null;
        pendingMove = false;

        if (!TrySetDestination(requestedPoint, out _)) return;

        pendingInteraction = interactable;
    }

    private bool TrySetDestination(Vector3 requestedPoint, out Vector3 destination)
    {
        destination = requestedPoint;

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh &&
            NavMesh.SamplePosition(requestedPoint, out NavMeshHit navHit,
                navMeshSampleDistance, agent.areaMask))
        {
            agent.isStopped = false;
            if (agent.SetDestination(navHit.position))
            {
                manualMotion = false;
                destination = navHit.position;
                return true;
            }
        }

        // Keep the prototype playable if the scene's NavMesh is missing or stale.
        // The blockout is open, so a direct ground-plane move is a useful fallback.
        BeginManualMotion(requestedPoint);
        destination = manualDestination;
        return true;
    }

    private void BeginManualMotion(Vector3 destination)
    {
        manualMotion = true;
        manualDestination = destination;
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    private void AdvanceManualMotion()
    {
        float speed = agent != null ? agent.speed : 3.2f;
        transform.position = Vector3.MoveTowards(
            transform.position, manualDestination, speed * Time.deltaTime);

        Vector3 direction = manualDestination - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, targetRotation, 540f * Time.deltaTime);
        }
    }

    private IEnumerator TraverseOffMeshLink()
    {
        traversingLink = true;
        cancelAfterLink = false;

        OffMeshLinkData linkData = agent.currentOffMeshLinkData;
        Vector3 start = transform.position;
        Vector3 end = linkData.endPos;
        end.y = start.y;
        float distance = Vector3.Distance(start, end);
        float duration = Mathf.Clamp(distance / Mathf.Max(1.5f, agent.speed), 0.45f, 0.9f);
        bool previousUpdatePosition = agent.updatePosition;
        bool previousUpdateRotation = agent.updateRotation;
        agent.updatePosition = false;
        agent.updateRotation = false;

        Vector3 direction = end - start;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            while (Quaternion.Angle(transform.rotation, targetRotation) > 2f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, targetRotation, 540f * Time.deltaTime);
                yield return null;
            }
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            Vector3 position = Vector3.Lerp(start, end, eased);
            position.y += Mathf.Sin(t * Mathf.PI) * 0.055f;
            transform.position = position;
            agent.nextPosition = position;
            yield return null;
        }

        transform.position = end;
        agent.nextPosition = end;
        agent.CompleteOffMeshLink();
        agent.updatePosition = previousUpdatePosition;
        agent.updateRotation = previousUpdateRotation;
        agent.nextPosition = transform.position;
        traversingLink = false;
        linkTraversal = null;

        if (cancelAfterLink)
        {
            pendingInteraction = null;
            pendingMove = false;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }
    }

    private void CompleteInteractionIfClose()
    {
        if (pendingInteraction == null) return;

        Vector3 requestedPoint = pendingInteraction.approachPoint != null
            ? pendingInteraction.approachPoint.position
            : pendingInteraction.transform.position;

        if (manualMotion)
        {
            if (Vector3.Distance(transform.position, requestedPoint) > interactionRange)
                return;
        }
        else
        {
            if (agent == null || !agent.isOnNavMesh || agent.pathPending)
                return;

            if (agent.hasPath)
            {
                if (agent.pathStatus == NavMeshPathStatus.PathInvalid)
                {
                    BeginManualMotion(requestedPoint);
                    return;
                }

                if (agent.pathStatus == NavMeshPathStatus.PathPartial &&
                    Vector3.Distance(agent.pathEndPosition, requestedPoint) > interactionRange)
                {
                    BeginManualMotion(requestedPoint);
                    return;
                }

                float stopRange = Mathf.Max(interactionRange, agent.stoppingDistance);
                if (agent.remainingDistance > stopRange) return;
            }
            else if (Vector3.Distance(transform.position, requestedPoint) > interactionRange)
            {
                BeginManualMotion(requestedPoint);
                return;
            }
        }

        BlockoutInteractable completedInteraction = pendingInteraction;
        pendingInteraction = null;
        pendingMove = false;
        manualMotion = false;
        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        completedInteraction.Interact();
    }

    private void CompleteMoveIfClose()
    {
        if (manualMotion)
        {
            if (Vector3.Distance(transform.position, moveDestination) > 0.15f) return;
            pendingMove = false;
            return;
        }

        if (agent == null || !agent.isOnNavMesh || agent.pathPending) return;

        if (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            agent.isStopped = true;
            agent.ResetPath();
            BeginManualMotion(moveDestination);
            return;
        }

        float stopRange = Mathf.Max(agent.stoppingDistance, 0.15f);
        float distance = agent.hasPath
            ? agent.remainingDistance
            : Vector3.Distance(transform.position, moveDestination);

        if (distance > stopRange) return;

        pendingMove = false;
    }

    private void CancelCommand()
    {
        if (traversingLink)
        {
            cancelAfterLink = true;
            return;
        }
        pendingInteraction = null;
        pendingMove = false;
        manualMotion = false;
        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }
}
