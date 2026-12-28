/* 32-bit x86 bridges to the game's own simulation thread.
   All return addresses are absolute addresses in this one Steam build. */
.intel_syntax noprefix
.def @feat.00
.scl 3
.type 0
.endef
.set @feat.00, 1
.text
.macro start name,addr,n
    .p2align 2
    .globl _\name
_\name:
    .set back, \addr + \n
.endm
.macro go to
    jmp dword ptr [.Ltarget\@]
.Ltarget\@:
    .long \to
.endm
.macro resume
    go back
.endm
.macro beginCall
    pushfd
    pushad
.endm
.macro endCall
    popad
    popfd
.endm
.macro pulse
    beginCall
    call _refresh
    endCall
.endm

/* Before simulation, after processing queued commands, and during time skips. */
start beforeTick,0x530ea9,10
    pulse
    inc edi
    mov [esi+0x14],edi
    and edi,0xff
    resume
start afterCommand,0x54723e,5
    pulse
    mov eax,[esp+0x14]
    inc eax
    resume
start afterQueue,0x547274,7
    pulse
    mov ecx,[esp+0x430]
    resume

/* pushad slot offsets, starting at saved EDI */
.set SAVE_edi,0
.set SAVE_esi,4
.set SAVE_ebp,8
.set SAVE_ebx,16
.set SAVE_edx,20
.set SAVE_ecx,24
.set SAVE_eax,28
.macro cargo dst, src
    beginCall
    .ifc \src,pair
        lea eax,[edx+eax]
        push eax
    .else
        push \src
    .endif
    call _capacity
    add esp,4
    .ifc \dst,fp
        push eax
        fild dword ptr [esp]
        add esp,4
    .else
        mov [esp+SAVE_\dst],eax
    .endif
    endCall
.endm
/* Ask for virtual capacity only at actual payload/UI reads. Structural
   capacity remains native for crew, shipyard work, construction and saves. */
start listTotal,0x410c41,6
    cargo fp,edi
    sub esp,8
    resume
start listLoaded,0x410c5f,6
    cargo edx,edi
    sub esp,8
    resume
start shipDetails,0x418f6f,9
    cargo ecx,edi
    mov ebp,[edi+0x11c]
    resume
start registerOne,0x41fd9f,10
    cargo fp,edi
    inc eax
    mov ecx,[0x6dd894]
    resume
start registerTwo,0x42078c,6
    cargo fp,edi
    mov cl,[edi+0xe]
    resume
start vesselPanel,0x48b25d,6
    cargo eax,edi
    mov [ebx+0xc],eax
    resume
start tradeLimit,0x48d795,5
    cargo eax,esi
    cmp ecx,eax
    resume
start tradeSize,0x48d7a1,6
    cargo eax,esi
    mov [ebx+0xc],eax
    resume
start equipment,0x48e942,10
    cargo eax,edi
    mov [esp+0x88],eax
    resume
start tradeLimit2,0x48f049,5
    cargo eax,esi
    cmp ecx,eax
    resume
start tradeSize2,0x48f056,7
    cargo eax,esi
    mov [esp+0x1c],eax
    resume
start tradeLimit3,0x48f26b,5
    cargo eax,esi
    cmp ecx,eax
    resume
start tradeSize3,0x48f277,6
    cargo eax,esi
    mov [ebx+0xc],eax
    resume
start convoyPanel,0x48ffa1,9
    cargo eax,edi
    mov ecx,[esi+0x5244]
    resume
start tradePanel,0x4a97ec,10
    cargo ecx,pair
    mov [esi+0x738],ecx
    resume
start shipOffice,0x4a9876,9
    cargo ecx,eax
    mov [esi+0x734],ecx
    resume
start shipWeapons,0x4a98d2,9
    cargo edx,eax
    mov [esi+0x734],edx
    resume
start shipTransfers,0x4aa5c0,7
    cargo edx,ecx
    mov [esp+0x18],eax
    resume
start convoyUpdate,0x501d51,6
    cargo ecx,eax
    mov ebx,[esi+4]
    resume
start freeConvoy,0x505d9e,9
    cargo ecx,eax
    mov ebx,[eax+0x11c]
    resume
start convoyCreate,0x50637d,6
    cargo eax,eax
    mov [esi+4],eax
    resume
start freeAtSea,0x5154f4,9
    cargo eax,esi
    mov ecx,[esi+0x11c]
    resume
start available,0x518418,5
    cargo ecx,esi
    mov eax,ebx
    resume
start availableUnits,0x518462,9
    cargo esi,ecx
    push edi
    mov edi,-316
    resume
start passengers,0x518656,6
    cargo edi,ecx
    lea eax,[eax+eax*4]
    resume
start autoCargo,0x518c28,6
    cargo ecx,esi
    sar ecx,2
    resume
start depart,0x519bc5,5
    cargo edx,ecx
    cmp eax,edx
    resume
start fitGuns,0x51a4fb,5
    cargo edi,ecx
    sub edi,ebx
    resume
.macro yard dst
    beginCall
    push esi
    call _panelSize
    add esp,4
    mov [esp+SAVE_\dst],eax
    endCall
    resume
.endm
start yardPanel,0x5f4fba,7
    yard edx
start yardDetails,0x5f8706,7
    yard eax
start lootA,0x6075b0,9
    cargo edx,eax
    mov ebx,[eax+0x11c]
    resume
start lootB,0x607690,9
    cargo edx,eax
    mov ebx,[eax+0x11c]
    resume
start lootC,0x60cd5b,9
    cargo ecx,edi
    mov edx,[edi+0x11c]
    resume
start lootD,0x61f09f,9
    cargo ecx,eax
    mov ebp,[eax+0x11c]
    resume
start dockA,0x633ea0,9
    cargo eax,edi
    mov edx,[edi+0x11c]
    resume
start dockB,0x634181,9
    cargo eax,edi
    mov edx,[edi+0x11c]
    resume
start dockC,0x63441d,9
    cargo eax,edi
    mov ebx,[edi+0x11c]
    resume

/* The native map scan has already zeroed the destination register.
   Keep the scaled result in all 32 bits for the squared comparison. */
start sightExisting,0x50d401,7
    beginCall
    push ebp
    movzx eax,word ptr [edi+0xfc]
    push eax
    push esi
    call _sightKeep
    add esp,12
    mov [esp+SAVE_eax],eax
    endCall
    resume
.macro scanWidth dst,first
    beginCall
    push \first
    movzx eax,word ptr [edi+0xfe]
    push eax
    push esi
    call _sightRange
    add esp,12
    mov [esp+SAVE_\dst],eax
    endCall
    resume
.endm
start sightWest,0x50d4a0,7
    scanWidth eax,1
start sightEast,0x50d6f7,7
    scanWidth edx,0

/* Carry speed in EAX, with all other registers intact. */
.macro speed src,battle
    push ecx
    push edx
    push \battle
    push \src
    call _sailing
    add esp,8
    pop edx
    pop ecx
    test eax,eax
.endm
start eta,0x516a2e,6
    speed ecx,0
    jz .LnormalEta
    mov ecx,eax
    go 0x516a9f
.LnormalEta:
    mov edx,[ecx+0x118]
    resume
start segment,0x516ea6,6
    speed esi,0
    jz .LnormalSegment
    mov word ptr [esi+0x1c],0x7fff
    mov word ptr [esi+0x20],0x7fff
    go 0x516f1f
.LnormalSegment:
    mov ecx,[esi+0x118]
    resume
start navigation,0x5170f0,6
    speed ecx,0
    jz .LnormalNav
    ret
.LnormalNav:
    mov edx,[ecx+0x118]
    resume
start battleSpeed,0x612960,6
    speed esi,1
    jz .LnormalBattle
    mov si,[esi+0x42]
    go 0x6129ce
.LnormalBattle:
    mov ecx,[esi+0x118]
    resume

/* Apply the combat limit to the final target before either rate limiter.
   Reproduce the original store and comparison for both paths. */
start battleLimit,0x626574,7
    beginCall
    push eax
    push dword ptr [ebp-0x3c]
    call _battleTarget
    add esp,8
    mov [esp+SAVE_eax],eax
    endCall
    mov [ebp-0x28],eax
    cmp dword ptr [ebp-0x3c],0
    resume

/* Only the two positive, rate-limited steps enter these bridges.
   Braking and heading are untouched. */
.macro rise motion,gap,dest,step
    beginCall
    push \step
    push \gap
    push \motion
    call _battleRise
    add esp,12
    add dword ptr [esp+SAVE_\dest],eax
    endCall
    resume
.endm
start riseFast,0x6265bb,5
    rise edx,ecx,eax,6032
start riseNormal,0x626607,6
    rise eax,edx,ecx,377

/* Combat records use distinct frame slots in the two simulation paths.
   Restore the original ECX load before continuing with the native tick. */
.macro reloadTick slot
    mov ecx,[ebp-\slot]
    beginCall
    push ecx
    call _reloadWeapons
    add esp,4
    endCall
    resume
.endm
start reloadA,0x61ad0c,6
    reloadTick 0x88
start reloadB,0x621aeb,6
    reloadTick 0x94

/* Branch only when the actual indexed ship belongs to this player. */
.macro shield ship,skip
    beginCall
    .ifc \ship,pair
        lea eax,[edx+eax]
        push eax
    .else
        push \ship
    .endif
    call _protectedShip
    add esp,4
    test eax,eax
    jz .Lpass\@
    endCall
    go \skip
.Lpass\@:
    endCall
.endm
start projectile,0x61f96f,5
    beginCall
    push ecx
    call _protectedBattle
    add esp,4
    test eax,eax
    jz .LnormalHit
    endCall
    xor eax,eax
    ret 12
.LnormalHit:
    endCall
    push ebp
    mov ebp,esp
    push -1
    resume
start boardLosses,0x61f66b,6
    beginCall
    push esi
    call _boarding
    add esp,4
    test al,1
    jz .LkeepA
    mov dword ptr [esp+SAVE_edx],0
.LkeepA:
    test al,2
    jz .LkeepB
    mov dword ptr [esp+SAVE_edi],0
.LkeepB:
    endCall
    test edi,edi
    mov [esp+0x18],edx
    resume
/* Surrender checks precede the two boarding casualty rolls. */
.macro surrender ship
    beginCall
    push \ship
    call _protectedBattle
    add esp,4
    test eax,eax
    jz .LnormalSurrender\@
    endCall
    test al,0
    resume
.LnormalSurrender\@:
    endCall
    test byte ptr [\ship+0x12a],0x20
    resume
.endm
start boardFlagA,0x61f27f,7
    surrender esi
start boardFlagB,0x61f2c9,7
    surrender eax
start wear,0x516ced,7
    shield esi,0x516cf9
    test byte ptr [0x6de4b4],3
    resume
start groupWear,0x502240,5
    shield esi,0x502261
    mov eax,[esi+0x18]
    sub eax,edx
    resume
start stormA,0x4e6cd5,5
    shield ecx,0x4e6ce2
    mov eax,[ecx+0x18]
    sub eax,edx
    resume
start stormB,0x4e6e41,5
    shield esi,0x4e6e52
    mov ecx,[esi+0x18]
    sub ecx,eax
    resume
start stormC,0x4e7069,7
    mov [esp+0x38],edx
    shield esi,0x4e707a
    mov ecx,[esi+0x18]
    resume
start remoteA,0x502f29,5
    shield eax,0x502f37
    sub ecx,esi
    mov [eax+0x18],ecx
    resume
start remoteB,0x5030a6,5
    shield ecx,0x5030b5
    mov edx,[ecx+0x18]
    test edx,edx
    resume
start remoteC,0x503200,5
    shield esi,0x50320d
    mov ecx,[esi+0x18]
    sub ecx,eax
    resume
start seaA,0x5054fb,6
    shield edi,0x5056a7
    mov ecx,[edi+0x18]
    sar eax,5
    resume
start seaB,0x50554e,7
    shield eax,0x50556b
    mov ebx,[eax+0x18]
    or [eax+0x3c],dx
    resume
start seaC,0x505593,6
    shield edi,0x50560f
    mov ebx,[edi+0x18]
    sar ecx,6
    resume
start seaD,0x5055df,7
    shield eax,0x5055fc
    mov ebx,[eax+0x18]
    or [eax+0x3c],dx
    resume
start seaE,0x50578a,6
    shield edi,0x505941
    mov ecx,[edi+0x18]
    sar eax,5
    resume
start seaF,0x5057e7,7
    shield eax,0x5057ff
    mov ebp,[eax+0x18]
    or [eax+0x3c],dx
    resume
start seaG,0x505827,6
    shield edi,0x5058a9
    mov edx,[edi+0x18]
    sar ecx,6
    resume
start seaH,0x50587e,7
    shield eax,0x505896
    mov ebp,[eax+0x18]
    or [eax+0x3c],dx
    resume

/* Preserve all owner-only controls. Foreign views get one native button. */
.macro buildingView work,skip
    cmp ecx,eax
    jne 1f
    resume
1:  beginCall
    push \work
    push ebx
    push esi
    call _addDemolish
    add esp,12
    endCall
    go \skip
.endm
start homeOpen,0x5af2bd,8
    buildingView 0,0x5af389
start workOpen,0x5a1bf2,12
    xor ecx,ecx
    mov cl,[esi+0x63f]
    buildingView 1,0x5a1c5e

/* The native enable value is a byte. Never override native restrictions. */
.macro buildingButton work,slot,button
    mov eax,[esp+\slot]
    beginCall
    push \work
    push esi
    call _allowDemolish
    add esp,8
    and byte ptr [esp+SAVE_eax],al
    endCall
    mov edx,[esi+\button]
    resume
.endm
start homeButton,0x5af658,10
    buildingButton 0,0x18,0xac
start workButton,0x5a2391,10
    buildingButton 1,0x14,0x27c

/* Only the Yes callback queues a request. Cancelled requests take the
   normal cleanup path, including destruction of the confirmation dialog. */
start demolishYes,0x5afe00,10
    lea ecx,[esp+4]
    beginCall
    push ecx
    call _prepareDemolish
    add esp,4
    test eax,eax
    jz 1f
    endCall
    push ecx
    mov ecx,0x6df2f0
    resume
1:  endCall
    go 0x5afe0f

start demolishCommand,0x53cf50,6
    beginCall
    push ecx
    call _processDemolish
    add esp,4
    test eax,eax
    jz 1f
    endCall
    sub esp,0x18
    push ebx
    push ebp
    push esi
    resume
1:  endCall
    ret

/* The original branch here is reached only for positive excess stock. */
start dailyRent,0x50020d,6
    beginCall
    push edi
    push esi
    call _waiveRent
    add esp,8
    test eax,eax
    jnz 1f
    endCall
    lea ecx,[eax+0x7cf]
    resume
1:  endCall
    go 0x500240

/* The displaced thiscall consumed office, primary and secondary amounts. */
start productionCost,0x4d3ac6,5
    push ecx
    call _settleProduction
    add esp,16
    resume

/* Divide projected production by the new full capacity for the utilization
   percentage. Staff, wages, and the production slider are unchanged. */
start utilization,0x4d422f,5
    beginCall
    push ebx
    call _productionFactor
    add esp,4
    mov edx,[esp+SAVE_esi]
    imul edx,eax
    mov [esp+SAVE_esi],edx
    imul eax,[esp+SAVE_ecx]
    mov [esp+SAVE_ecx],eax
    endCall
    mov al,[edi+7]
    cmp al,0x18
    resume

/* Accepted ballots. ECX at the last site points into the four remaining
   candidate totals; EDX is the choice. The saved order is at ESP+8. */
.macro ballotAt task,order,kind
    beginCall
    push \kind
    push \order
    push \task
    call _ballot
    add esp,12
    endCall
.endm
start townVote,0x53b16b,5
    ballotAt ebp,esi,0x2e
    mov eax,[esi+4]
    xor edi,edi
    resume
start hanseVote,0x53ac39,9
    mov ecx,[esi+8]
    add byte ptr [ecx+eax+0x10],dl
    ballotAt eax,esi,0x21
    lea eax,[ecx+eax+0x10]
    resume
start leaderVote,0x53abbb,5
    add byte ptr [ecx],al
    beginCall
    lea eax,[ecx-0x10]
    sub eax,edx
    mov edx,[esp+36+8]
    push 0x20
    push edx
    push eax
    call _ballot
    add esp,12
    endCall
    add esp,0x10
    resume

.macro maxCheck merchant
    beginCall
    push \merchant
    call _maxRep
    add esp,4
    test eax,eax
    jz 1f
    mov dword ptr [esp+SAVE_eax],0x7fff
    endCall
.endm
start repWorld,0x4f73d0,7
    maxCheck ecx
    ret
1:  endCall
    push ecx
    mov edx,[ecx+0x2fc]
    resume
start repLocal,0x4f958d,6
    maxCheck ecx
    ret 4
1:  endCall
    fld dword ptr [0x672f58]
    resume
start repCandidate,0x4f775a,8
    maxCheck esi
    jmp 2f
1:  endCall
2:  xor ecx,ecx
    mov cl,[0x6737b8]
    resume
.macro readRep merchant,town
    beginCall
    push \town
    push \merchant
    call _repBits
    add esp,8
    push eax
    fld dword ptr [esp]
    add esp,4
    endCall
    resume
.endm
start repPrice,0x4f3744,7
    readRep ecx,eax
start repRankA,0x4f7883,7
    readRep esi,ebx
start repRankB,0x4f798e,7
    readRep esi,ebx
start repRankC,0x4f79ff,7
    readRep esi,ebx
start repRankD,0x4f7a71,7
    readRep esi,ebx
start repRankE,0x4f7abe,7
    readRep esi,ebx
start repPost,0x4f7b8c,7
    readRep ecx,eax

/* Widen reads only, keep building counts and save fields in native units. */
.macro storeUnits dst,office,mode=0
    beginCall
    push \mode
    push \office
    call _storageRead
    add esp,8
    mov [esp+SAVE_\dst],eax
    endCall
.endm
.macro tradeUpdate same,changed
    storeUnits ecx,eax
    imul edx,ecx,2000
    mov eax,[esi+0x738]
    cmp eax,edx
    jne 1f
    go \same
1:  mov eax,edx
    mov [esi+0x738],eax
    go \changed
.endm
start officeTradeA,0x4a854e,14
    tradeUpdate 0x4a858c,0x4a85a2
start officeTradeB,0x4a87f3,14
    tradeUpdate 0x4a8831,0x4a8843
start officeTradeC,0x4a89e8,7
    storeUnits eax,ebp
    resume
start officeTradeD,0x4a8a1e,7
    storeUnits eax,ebp
    resume
start officeTradeE,0x4a97b8,7
    storeUnits ecx,eax
    resume
start officeTradeF,0x4a9837,7
    storeUnits ecx,eax
    resume
start officeTradeG,0x4a9890,7
    storeUnits ecx,eax
    resume
start officeTradeH,0x4a98e7,7
    storeUnits ecx,eax
    resume
start officeRent,0x5001dc,7
    storeUnits ecx,esi
    resume
start officeRisk,0x500c50,7
    storeUnits eax,esi
    resume
start officeRatio,0x500cd6,7
    storeUnits ecx,esi
    resume
start officeTotal,0x5dcaa1,7
    storeUnits eax,edi,1
    resume
start officePlanned,0x5dcac5,7
    storeUnits eax,edi,2
    resume
.macro warehouseUnits
    beginCall
    push esi
    call _perWarehouse
    add esp,4
    mov [esp+SAVE_ecx],eax
    endCall
    resume
.endm
start warehouseInfo,0x5a828e,6
    warehouseUnits
start warehouseFuture,0x5a831e,6
    warehouseUnits
.macro tradeLabel
    beginCall
    push edx
    push esi
    call _storageLabel
    add esp,8
    mov [esp+SAVE_edx],eax
    endCall
    push edx
.endm
start officeShowA,0x4a8601,7
    tradeLabel
    push ecx
    push 0x6bb010
    resume
start officeShowB,0x4a8964,7
    tradeLabel
    mov edx,[esi+0x5e8]
    resume
start officeShowC,0x4a8b0f,8
    tradeLabel
    push ecx
    lea edx,[esi+0x728]
    resume

/* A solo ship and each convoy member lose one fixed-point unit at sea.
   The native low-byte test still runs on the resulting value. */
.macro moraleStep
    beginCall
    push esi
    call _holdMorale
    add esp,4
    test eax,eax
    jnz 1f
    dec word ptr [esi+0x3e]
1:  endCall
    mov al,[esi+0x3e]
    resume
.endm
start moraleConvoy,0x50238f,7
    moraleStep
start moraleSolo,0x506c70,7
    moraleStep

/* Keep the initial ship-list comparison flags. The limit then becomes
   the nearest predicted distance, so scale it only at initialization. */
start coastSearch,0x5fe0f4,8
    beginCall
    push ebp
    call _coastRange
    add esp,4
    mov [esp+36+0x28],eax
    endCall
    resume
start coastDistance,0x5fe515,6
    beginCall
    push eax
    push ebp
    call _coastFalloff
    add esp,8
    mov [esp+SAVE_eax],eax
    endCall
    mov ebx,[esp+0x10]
    xor ecx,ecx
    resume
start coastShot,0x5fe63a,6
    beginCall
    push dword ptr [esp+36+0x5c]
    push ebp
    call _coastDamage
    add esp,8
    mov [esp+36+0x5c],eax
    endCall
    mov eax,[esp+0x18]
    xor esi,esi
    resume

/* Castle view and off-screen sieges use the same damage accumulator. */
start landVolley,0x629215,9
    beginCall
    lea eax,[esp+36]
    push eax
    push esi
    call _siegeDamage
    add esp,8
    endCall
    mov eax,[esp+0x20]
    and eax,0xff
    resume
start landPursuit,0x62900c,5
    add eax,eax
    beginCall
    push eax
    push esi
    call _pursuitHit
    add esp,8
    mov [esp+SAVE_eax],eax
    endCall
    mov ecx,[esi+4]
    resume
start armedGate,0x629276,6
    beginCall
    push esi
    call _gateHit
    add esp,4
    mov ecx,[esi+4]
    cmp ecx,eax
    jbe 1f
    sub ecx,eax
    mov [esi+4],ecx
    endCall
    go 0x629291
1:  endCall
    mov eax,[esi+4]
    go 0x629286

start landView,0x6284c3,5
    mov eax,0x62e970
    call eax
    beginCall
    push esi
    call _drawSupport
    add esp,4
    endCall
    resume
.macro pixelTest
    pushad
    push ebx
    call _towerPixels
    add esp,4
    cmp edi,eax
    popad
    resume
.endm
start landEngine,0x62eb03,6
    pixelTest
start landRanged,0x62ec48,6
    pixelTest
start landFallback,0x62ec79,6
    pixelTest
start landFront,0x62ed22,6
    pixelTest
