using System.Collections;
using UnityEngine;
using UnityEngine.XR;

public partial class RitualHostMealPreview
{
    IEnumerator HostessEats()
    {
        participantTarget = false;
        if (RitualHostMotion.BeginStanding(opening.female))
            yield return new WaitForSeconds(1.2f);
        SetStage("HostessReturnToSeat");yield return Move(opening.femaleSeat.position);if(Failure!=null)yield break;
        yield return Face(RitualArrivalPlacement.SeatPosition(player));Bool("SitDown",true);yield return new WaitForSeconds(1.2f);
        selfFeeding = offering = true;
        SetStage("HostessEating");
        for (float elapsed = 0f; elapsed < 2f; elapsed += Time.deltaTime)
        {
            progress = Mathf.SmoothStep(0f, 1f, elapsed / 2f);
            yield return null;
        }
        progress = 1f;
        yield return new WaitForSeconds(.45f);

        SetStage("HostessRetracting");
        for (float elapsed = 0f; elapsed < 1.4f; elapsed += Time.deltaTime)
        {
            progress = 1f - Mathf.SmoothStep(0f, 1f, elapsed / 1.4f);
            yield return null;
        }
        progress = 0f;
        selfFeeding = offering = false;
        yield return new WaitForSeconds(.3f);

        SetStage("HostessResponse");
        FemaleResponsePlayCount++;
        FemaleVoice.Play();
        yield return null;
        while (FemaleVoice.isPlaying) yield return null;
        yield return new WaitForSeconds(.3f);
    }

    IEnumerator OfferPiece()
    {
        Bool("SitDown", true);
        yield return new WaitForSeconds(1.45f);
        var piece = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        piece.name = "RicePuff";
        Destroy(piece.GetComponent<Collider>());
        piece.transform.localScale = new Vector3(.045f, .033f, .039f);
        var surface = piece.GetComponent<Renderer>();
        surface.sharedMaterial = tray.GetComponentInChildren<Renderer>().sharedMaterial;
        var tint = new MaterialPropertyBlock();
        var pickupHighlight = new Color(.22f, 1f, .85f);
        tint.SetColor("_BaseColor", pickupHighlight);
        tint.SetColor("_Color", pickupHighlight);
        surface.SetPropertyBlock(tint);
        var hands = player.playerAnimator.GetComponent<FemaleHandTrackingPreview>();
        if (!hands)
        {
            Destroy(piece);
            Block("Missing player hand tracking for the meal");
            yield break;
        }

        bool reoffering = false;
        while (true)
        {
            piece.transform.SetParent(tray.transform, true);
            piece.transform.position = FoodCenter + Vector3.up * .05f;
            foodReceiveReady = false;
            SetStage("AwaitFoodReceive");
            response.ShowInstruction(reoffering
                ? "Should I take the piece from the tray again?"
                : "Should I take a piece from the bowl?");
            while (!foodReceiveReady)
            {
                if (!RitualWatchAgain.SuppressInput && hands.LeftTarget && hands.RightTarget)
                {
                    bool left = RitualXRInput.IsTracked(XRNode.LeftHand) && hands.TracksLeftWrist;
                    bool right = RitualXRInput.IsTracked(XRNode.RightHand) && hands.TracksRightWrist;
                    SelectHand(left, hands.LeftTarget.position, right, hands.RightTarget.position);
                }
                yield return null;
            }

            var hand = choseLeft ? hands.LeftTarget : hands.RightTarget;
            piece.transform.SetParent(hand, true);
            piece.transform.position = hand.position;
            SetStage("AwaitPieceAtMouth");
            response.ShowInstruction("Should I bring it to my mouth?");
            float held = 0f, lost = 0f, headLost = 0f;
            string lastTrackingHint = "";
            while (held < .2f && lost < 2f)
            {
                if (!RitualWatchAgain.SuppressInput)
                {
                    bool tracked = RitualXRInput.IsTracked(choseLeft ? XRNode.LeftHand : XRNode.RightHand)
                        && (choseLeft ? hands.TracksLeftWrist : hands.TracksRightWrist);
                    if (tracked)
                    {
                        if (lost > 0f)
                        {
                            piece.transform.SetParent(hand, true);
                            piece.transform.position = hand.position;
                        }
                        lost = 0f;
                        bool headTracked = RitualXRInput.IsTracked(XRNode.Head);
                        headLost = headTracked ? 0f : headLost + Time.unscaledDeltaTime;
                        held = headTracked && Vector3.Distance(piece.transform.position, ParticipantMouthTarget) < .14f
                            ? held + Time.deltaTime : 0f;
                    }
                    else
                    {
                        if (lost == 0f) piece.transform.SetParent(transform, true);
                        lost += Time.unscaledDeltaTime;
                        headLost = 0f;
                        held = 0f;
                    }

                    string trackingHint = lost >= .35f ? "Should I bring the hand holding the food back into view?"
                        : headLost >= .35f ? "Can I wait for my headset tracking to return?" : "";
                    if (trackingHint != lastTrackingHint)
                    {
                        lastTrackingHint = trackingHint;
                        response.ShowInstruction(trackingHint.Length > 0 ? trackingHint : "Should I bring it to my mouth?",
                            immediate: trackingHint.Length > 0);
                    }
                }
                yield return null;
            }
            if (held >= .2f) break;
            reoffering = true;
        }
        Destroy(piece);
        SetStage("AwaitPlayerResponse");
        yield return response.Begin(acceptNod: true, useMealGuidance: true);
        while (!response.Accepted) yield return null;
        PlayerResponses++;
        SetStage("PlayerAcknowledged");
        yield return new WaitForSeconds(.7f);
    }

}
