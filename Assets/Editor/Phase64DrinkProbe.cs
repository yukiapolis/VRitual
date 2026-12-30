using System;
using UnityEngine;

// Input-only extension of the ceremony fixture. Start after the second bow.
// Variants: 0 normal, 1 withdraw / lost hand, 2 idle / switch, 3 raise / pre-position, 4 quick wrist translation.
public sealed class Phase64DrinkProbe
{
    readonly RitualOpeningPreview host;
    readonly RitualDrinkPreview drink;
    readonly PlayerController player;
    readonly FemaleHandTrackingPreview hands;
    readonly Action<string> note, shot;
    readonly Action<Transform,Vector3,Quaternion> head;
    readonly Action<Vector3,Vector3,bool,bool,bool> input;
    readonly int variant;
    readonly bool female;
    string stage;
    int demos, sips;
    Transform water;
    Quaternion resting;
    AudioSource slosh;
    bool surfaceMovedWithSound;
    float returnStart, since, realSince, backward, highestRim, highestPalm;
    bool sawHelp, withdrew, loss, preplaced, held, raised, done;
    Vector3 seated, forward, right, received, lowered;
    float Age => Time.time-since;
    float RealAge => Time.unscaledTime-realSince;

    public Phase64DrinkProbe(RitualOpeningPreview host, PlayerController player, FemaleHandTrackingPreview hands,
        Action<string> note, Action<Transform,Vector3,Quaternion> head,
        Action<Vector3,Vector3,bool,bool,bool> input, Action<string> shot, int variant)
    {
        if (variant<0 || variant>4) throw new ArgumentOutOfRangeException(nameof(variant));
        this.host=host;
        this.player=player;
        this.hands=hands;
        this.note=note;
        this.head=head;
        this.input=input;
        this.shot=shot;
        this.variant=variant;
        female=RitualSession.SelectedGender==Gender.Woman;
        drink=host.GetComponent<RitualDrinkPreview>();
    }

    static void Check(bool success,string message)
    {
        if(!success)throw new InvalidOperationException("Drink probe: "+message);
    }

    public bool Drive()
    {
        if(done)return true;
        Check(drink && drink.Failure==null,drink?drink.Failure:"No drinking component");
        if(stage==null)
        {
            seated=player.playerRigRoot.InverseTransformPoint(player.controlledCamera.position);
            forward=RitualArrivalPlacement.SeatForward(player);
            right=RitualArrivalPlacement.SeatRight(player);
            note($"Phase64 drink variant={variant} female={female} eye={player.controlledCamera.position:F3}");
        }
        if(stage!=drink.Stage) Enter();
        Check(RealAge<55f,"stalled in "+stage);
        Check(drink.OfferCount<=2 && drink.DrinkingCount<=1 && drink.CompletionCount<=1,"repeated offer, sip or completion");
        Check(!drink.HintVisible || RealAge>=14.8f,"premature drink help");
        sawHelp|=drink.HintVisible;
        if(stage=="Complete")
        {
            Verify();
            done=true;
            return true;
        }

        var lap=player.playerAnimator.GetBoneTransform(HumanBodyBones.Hips).position+forward*.10f+Vector3.up*.03f;
        Vector3 l=lap-right*.18f,r=lap+right*.18f;
        bool lost=false,confirm=false;
        if(female) Female(ref l,ref r,ref lost);
        else Male(ref r,ref confirm);

        var eye=player.playerRigRoot.TransformPoint(seated)-forward*backward;
        var view=Quaternion.LookRotation(forward);
        if(female && (stage=="AwaitCupReceive" || stage=="AwaitCupReturnPose" || stage=="TakingCupBack"))
            view=Quaternion.LookRotation(drink.CupReturnTarget-eye);
        if(stage=="AwaitDrinkResponse" || stage=="DrinkPause")
            view=Quaternion.LookRotation(host.femaleVisible.GetBoneTransform(HumanBodyBones.Head).position-eye);
        if(stage=="HostDrinking" || stage=="PlayerDrinking")
        {
            highestRim=Mathf.Max(highestRim,drink.RimError);
            highestPalm=Mathf.Max(highestPalm,drink.HostHandError);
        }
        head(player.controlledCamera,eye,view);
        input(l,r,lost,confirm,false);
        return false;
    }

    void Enter()
    {
        stage=drink.Stage;
        since=Time.time;
        realSince=Time.unscaledTime;
        note($"Drink/{stage} offers={drink.OfferCount} cup={drink.CupCenter:F3} grip={drink.HostHandError:F3} rim={drink.RimError:F3} guest={drink.GuestHolding} left={drink.GuestLeft} sip={drink.SipHold:F2} lower={drink.LowerHold:F2} source={drink.SkipSource}");
        if(stage=="HostDrinking")demos++;
        if(stage=="AwaitCupAtMouth" || stage=="PlayerDrinking")sips++;
        if(stage=="PlayerHoldingCup")
        {
            Check(drink.GuestHolding,"cup never transferred");
            received=drink.CupCenter;
            held=true;
            if (variant==4)
            {
                water=host.Space.Props.cup.Find("Visual/DrinkLiquid");
                slosh=host.Space.Props.cup.Find("CupWaterAudio")?.GetComponent<AudioSource>();
                Check(water && slosh,"missing water mesh or emitter");
                resting=water.localRotation;
            }
        }
        if(stage=="AwaitCupReturnPose") returnStart=Time.time;
        if(stage=="TakingCupBack") Check(Time.time-returnStart>.30f,"Stationary cup returned before gesture");
        if(stage=="AwaitCupLowered")
        {
            Check(drink.HasSipped && drink.SipHold>=.599f,"early sip");
            lowered=drink.PlayerSipCenter-Vector3.up*.265f+forward*.17f;
        }
        if(stage=="RecoveringCupTracking")
            Check(variant==1 && loss && drink.HasSipped,"unexpected loss of the cup");
        if(stage=="WithdrawingPlayerCup" && variant==1 && drink.OfferCount==1)
        {
            Check(!drink.HasSipped && drink.DrinkingCount==0 && backward>.06f,"first offer did not withdraw");
            withdrew=true;
        }
        Check(stage!="HostAcknowledgesDrink","obsolete nod response");
        if(stage=="HostDrinking" || stage=="TakingCupBack" || stage=="PlayerDrinking" ||
           stage=="AwaitCupReceive" || stage=="PlayerOffering")
            shot($"64-{stage}-{drink.OfferCount}-{drink.TrackingRecoveryCount}");
    }

    float Blend(float delay, float span) => Mathf.SmoothStep(0f,1f,(Age-delay)/span);
    Vector3 Wrist(Vector3 at,bool left)
    {
        var target=left?hands.LeftTarget:hands.RightTarget;
        return drink.CupPalmTarget(at,left)-RitualPropGrip.TrackedPalmOffset(player.playerAnimator,left,target);
    }
    void Male(ref Vector3 r,ref bool confirm)
    {
        Check(!drink.GuestHolding,"male participant took ownership");
        if(stage=="PlayerOffering")
        {
            Check(drink.OfferReady && !drink.HasSipped && drink.DrinkingProgress==0,"early drinking");
            if(Age>.1f)Check(Vector3.Distance(drink.CupCenter,drink.PlayerMouth)>.15f,"presentation too close to lips");
            if(variant==3)
            {
                r=Vector3.Lerp(r,Wrist(drink.CupCenter,false),Blend(.30f,.58f));
                raised|=Age>.70f;
            }
            else if(variant!=2) confirm=RealAge>.52f && RealAge<1.10f;
        }
        if(variant==2)
            Check(stage!="ApproachPlayerLips" && !drink.HasSipped && drink.DrinkingProgress==0,"idle participant drank");
        if(variant!=1 || drink.OfferCount!=1) return;
        if(stage=="PlayerDrinking")backward=.135f*Blend(.28f,.33f);
        if(stage=="WithdrawingPlayerCup")backward=Mathf.Max(backward,.135f*Blend(0,.15f));
        if(stage=="WaitingToReoffer")backward=.135f*(1-Blend(.18f,.45f));
    }

    void Female(ref Vector3 l,ref Vector3 r,ref bool lost)
    {
        bool transferLeft=variant==1 && loss || variant==2 && drink.HandSwitchCount>0;
        var at=received;
        switch(stage)
        {
            case "PresentPlayerCup":
                if(variant==3)r=Wrist(drink.CupReturnTarget,false);
                return;
            case "AwaitCupReceive":
                if(variant==3)
                {
                    if(Age>1f && Age<1.42f)
                    {
                        Check(!drink.GuestHolding && drink.TransferCount==0,"pre-positioned hand took cup");
                        preplaced=true;
                    }
                    var amount=1-Blend(1.42f,.38f)+Blend(2.15f,.60f);
                    r=Vector3.Lerp(r,Wrist(drink.CupCenter,false),amount);
                }
                else if(transferLeft)
                {
                    lost=true;
                    l=Vector3.Lerp(l,Wrist(drink.CupCenter,true),Blend(.36f,.56f));
                }
                else r=Vector3.Lerp(r,Wrist(drink.CupCenter,false),Blend(.36f,.56f));
                return;
            case "PlayerHoldingCup":break;
            case "AwaitCupAtMouth":
                if(variant==2)
                {
                    Check(Age<6f || drink.GuestLeft,"new left hand did not take cup");
                    if(!drink.GuestLeft)
                    {
                        l=Vector3.Lerp(l,Wrist(received,true),Blend(.30f,.52f));
                        r=Wrist(received,false);
                        return;
                    }
                }
                if (variant==4)
                {
                    float angle=Quaternion.Angle(resting,water.localRotation);
                    if (angle>.35f && slosh.isPlaying && !surfaceMovedWithSound)
                    {
                        surfaceMovedWithSound=true;
                        note($"Liquid tilt={angle:F2}deg audio={slosh.isPlaying} beforeSip={!drink.HasSipped}");
                    }
                    at=Vector3.Lerp(received,drink.PlayerSipCenter,Blend(2f,.85f))
                        +right*.14f*(Blend(.45f,.20f)-Blend(.95f,.65f));
                }
                else at=Vector3.Lerp(received,drink.PlayerSipCenter,Blend(variant==2?1.65f:.4f,.73f));
                break;
            case "AwaitCupLowered":
                if(variant==1 && !drink.GuestLeft)
                {
                    r=Wrist(drink.PlayerSipCenter,false);
                    lost=loss=Age>.08f;
                    return;
                }
                at=Vector3.Lerp(drink.PlayerSipCenter,lowered,Blend(.35f,.7f));
                break;
            case "RecoveringCupTracking":
                lost=true;
                return;
            case "ReturningForPlayerCup":
                Check(drink.LowerHold>=.349f,"cup retrieved before lowering");
                at=lowered;
                break;
            case "AwaitCupReturnPose":
                at=Vector3.Lerp(lowered,drink.CupReturnTarget,Blend(.25f,.53f));
                break;
            case "TakingCupBack":at=drink.CupReturnTarget;break;
            default:return;
        }
        if(transferLeft)l=Wrist(at,true);
        else r=Wrist(at,false);
    }

    void Verify()
    {
        note($"Drink end sip={drink.DrinkingCount} skipped={drink.PlayerSkippedDrink} skip={drink.SkipSource} hold={drink.ReturnContact:F3} switches={drink.HandSwitchCount} recoveries={drink.TrackingRecoveryCount} peakHostHand={highestPalm:F3} peakRim={highestRim:F3}");
        Check(demos==1 && !drink.CupHeld && host.Space.Props.CupDocked && drink.CompletionCount==1,"demo or final cup docking");
        if(!female && variant==2)
        {
            Check(sawHelp && drink.PlayerSkippedDrink && drink.SkipSource=="Timeout" && !drink.HasSipped &&
                drink.DrinkingCount==0 && drink.OfferCount==2,"passive timeout outcome");
            return;
        }
        Check(drink.DrinkingCount==1 && drink.HasSipped && !drink.PlayerSkippedDrink &&
            drink.SkipSource=="None","guest drink not completed");
        if(female)
        {
            Check(held && sips==1 && drink.ReturnContact>=.249f && !drink.GuestHolding,"female cup ownership or sip count");
            if(variant==1)Check(loss && drink.TrackingRecoveryCount==1 && drink.HandSwitchCount==1,"post-sip recovery");
            Check(drink.LowerHold>=.349f,"early return");
            if(variant==2)Check(drink.HandSwitchCount==1 && drink.TrackingRecoveryCount==0,"switch without loss");
            if(variant==4)Check(surfaceMovedWithSound && Quaternion.Angle(resting,water.localRotation)<.1f,"water did not move with sound and settle");
            if(variant==3)Check(preplaced && drink.TransferCount==1,"early pre-positioned reach");
        }
        else
        {
            Check(drink.OfferCount==(variant==1?2:1),"unexpected offers");
            if(variant==1)Check(withdrew && sips==2,"did not retry");
            if(variant==3)Check(raised,"no hand signal");
        }
    }
}
