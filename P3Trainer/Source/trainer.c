/* Patrician III, English Steam build. In-process, single-player ASI.
 * Game data is only touched on the simulation thread, between operations.
 * No polling thread or serialized changes to ship capacity / speed. */
#define WIN32_LEAN_AND_MEAN
#define _WIN32_WINNT 0x0601
#include <windows.h>
#include <stdint.h>

typedef uint8_t u8;
typedef uint16_t u16;
typedef uint32_t u32;
typedef int32_t i32;
#define PTR(x) ((u8 *)(uintptr_t)(x))
#define B(p,o) (*(u8  *)(PTR(p)+(o)))
#define W(p,o) (*(u16 *)(PTR(p)+(o)))
#define D(p,o) (*(u32 *)(PTR(p)+(o)))
#define S(p,o) (*(i32 *)(PTR(p)+(o)))
#define P(p,o) (*(u8 **)(PTR(p)+(o)))
#define COUNT(a) (sizeof(a)/sizeof(*(a)))
enum { MONEY=1, HULL=2, CARGO=4, MAP_SPEED=8, GOODS=16, WEAPONS=32, BATTLE_SPEED=64,
       DEMOLISH=128, PRODUCTION=256, NO_RENT=512, RELOAD=1024, SIGHT=2048,
       INSTANT=4096, STORAGE=8192, REPUTATION=16384, CREW=32768, VOTES=65536,
       MORALE=131072, GARRISON=262144, COAST=524288, TOWERS=1048576,
       NEW19=INSTANT|STORAGE|REPUTATION|CREW|VOTES,
       DEFENSE=GARRISON|COAST|TOWERS, NEW20=MORALE|DEFENSE, ALL=2097151 };
enum { GOODS_COUNT=1000 };
/* Sight is entered as a multiplier and stored internally in hundredths. */
enum { CASH, MAP_BONUS, RISE_BONUS, LIMIT_BONUS, ARMS, BATCHES, RELOAD_BONUS, SIGHT_X100, STORE_X,
       SOLDIER_HIT, SEA_RANGE, SEA_HIT, LAND_RANGE, LAND_HIT, FIELDS };
static const u32 defaults[FIELDS]={5000000,100,100,50,200,10,100,200,1000,100,100,100,100,100};
static const u32 maximum[FIELDS]={999999999,1000,1000,1000,9999,100,1000,10000,3000,1000,1000,1000,1000,1000};
static u32 values[FIELDS];
enum { WORLD=0x6de4a0, FLEET=0x6dd7a0, SESSION=0x6df2f0, LOCAL_ID=0x6dfc14 };
enum { SHIP_SIZE=0x180, MERCHANT_SIZE=0x650, OFFICE_SIZE=0x44c };

static u32 enabled;
static WCHAR config[MAX_PATH];
static DWORD lastRead;
static BOOL firstRead=TRUE;
static HANDLE mapping;
/* This page is a one-way status indicator. No addresses, commands or saves. */
typedef struct {
    u32 format, installed, active, mask, ships, offices, cash, firstBase, firstMax;
    u32 stock, arms, ticks, player, shipHp, friendlyHits, movement, generation;
    u32 revision, storageLimit, boostedSteps, townRemoved, merchantOrders;
    u32 productionRuns, rentWaivers;
    u32 mapRuns, mapBase, mapSpeed, battleRuns, battleBase, battleMax;
    u32 applied[STORE_X], invalid;
    u32 reloadStarts, reloadReady, reloadTicks, reloadSide;
    u32 sightScans, sightBase, sightRange, sightHeld, sightDistance2;
    u32 storageFactor, towns, firstCrew, firstFull, staffed;
    u32 buildings, officesBuilt, ballots, lastVote, worldRep;
    u32 defense[FIELDS-SOLDIER_HIT], mayorTowns, firstMorale;
} Status;
_Static_assert(sizeof(Status)==65*4, "Panel status layout");
static volatile Status *panel;
static u32 avoided, sailCalls, boosts;

static u8 *player(void) {
    u32 id=D(LOCAL_ID,0);
    if ((D(SESSION,0)&12) || id>=W(WORLD,10) || id>=255 ||
        !P(WORLD,0x78) || !D(WORLD,16) || D(WORLD,16)>40) return NULL;
    u8 *m=P(WORLD,0x78)+id*MERCHANT_SIZE;
    return W(m,8)==0 ? m : NULL;
}
static BOOL own(const u8 *s) {
    u8 *base=P(FLEET,4);
    u32 delta=(u32)(uintptr_t)s-(u32)(uintptr_t)base;
    if (!base || delta>=W(FLEET,0xf4)*SHIP_SIZE || delta%SHIP_SIZE) return FALSE;
    return B(s,0)==D(LOCAL_ID,0) && player()!=NULL;
}
static u8 *shipForBattle(const u8 *b) {
    if (!b || !P(FLEET,4)) return NULL;
    u32 i=D(b,4);
    if (i>=W(FLEET,0xf4)) return NULL;
    return P(FLEET,4)+SHIP_SIZE*i;
}
int protectedShip(u8 *s) {
    return (enabled&HULL) && own(s);
}
/* The combat motion record starts at battle + 4 with the fleet index. */
static BOOL boostBattle(const u8 *motion) {
    if (!(enabled&BATTLE_SPEED) || !motion || !P(FLEET,4)) return FALSE;
    u32 i=D(motion,0);
    return i<W(FLEET,0xf4) && own(P(FLEET,4)+SHIP_SIZE*i);
}
/* Round once, without overflowing a 32-bit intermediate or requiring a CRT.
   Preserve the original speed if it cannot be scaled as a signed game value. */
static u32 faster(u32 speed, u32 bonus) {
    u32 factor=100+bonus;
    u32 tail=((speed%100)*factor+50)/100;
    if (speed/100>(0x7fffffffu-tail)/factor) return speed;
    return (speed/100)*factor+tail;
}
/* Use the final fixed-point target after captain, wind and sail settings.
 * This keeps full precision and leaves non-movement combat comparisons alone. */
u32 battleTarget(const u8 *motion, u32 target) {
    if (!target || target>0x55555554u || !boostBattle(motion)) return target;
    u32 limit=faster(target,values[LIMIT_BONUS]);
    if (panel) {
        panel->battleBase=target; panel->battleMax=limit; ++panel->battleRuns;
    }
    return limit;
}
/* The engine has already checked gap > step. */
u32 battleRise(const u8 *motion, u32 gap, u32 step) {
    if (!values[RISE_BONUS] || !boostBattle(motion)) return step;
    u32 rise=faster(step,values[RISE_BONUS]);
    ++boosts;
    return gap<rise ? gap : rise;
}
/* Every successful broadside starts its own 150-unit countdown. Both
   combat loops subtract 1 (or 1+15 in fast simulation) immediately after
   this call. Apply only the extra progress and leave the native checks,
   shot creation and unrelated timers intact. The fleet count is a WORD. */
enum { FULL_RELOAD=150 };
typedef struct { u8 fraction, ticks; } Reload;
static Reload loading[UINT16_MAX+1][2];
void reloadWeapons(u8 *battle) {
    if (!battle || !W(battle,0x130) || !own(shipForBattle(battle))) return;
    u8 *fight=P(battle,0x12c);
    if (!fight) return;
    u32 step=B(fight,0xac8) ? 16 : 1;
    u32 bonus=(enabled&RELOAD) ? values[RELOAD_BONUS] : 0;
    Reload *sides=loading[D(battle,4)];
    for (u32 i=0;i<2;i++) {
        u8 *timer=&B(battle,0x130+i);
        u32 left=*timer;
        if (!left || left>FULL_RELOAD) continue;
        Reload *r=sides+i;
        if (left==FULL_RELOAD) {
            r->fraction=0;
            r->ticks=0;
            if (panel) ++panel->reloadStarts;
        }
        /* Accumulate hundredths per ship and side, including small boosts
           like 1%. Discard surplus on completion, never across volleys. */
        u32 progress=bonus*step+r->fraction;
        u32 extra=progress/100;
        r->fraction=(u8)(progress%100);
        if (extra) *timer=(u8)(extra>=left ? 0 : left-extra);
        ++r->ticks;
        if (left<=step+extra) {
            if (panel) {
                panel->reloadTicks=r->ticks;
                panel->reloadSide=i;
                ++panel->reloadReady;
            }
            r->fraction=0;
            r->ticks=0;
        }
    }
}
int protectedBattle(u8 *b) {
    if (!(enabled&HULL) || !own(shipForBattle(b))) return 0;
    ++avoided;
    return 1;
}
/* Return bit 0 for the first ship, bit 1 for the second. */
u32 boarding(u8 *b) {
    if (!(enabled&HULL)) return 0;
    u8 *fight=P(b,0x12c);
    u8 *other=P(P(fight,4),W(b,0x128)*4);
    return (u32)protectedBattle(b) | ((u32)protectedBattle(other)<<1);
}
static u32 expanded(u8 *s) {
    u32 original=D(s,0x10);
    return (enabled&CARGO) && original<=200000 ? original*100u : original;
}
u32 capacity(u8 *s) {
    return (enabled&CARGO) && own(s) ? expanded(s) : D(s,0x10);
}
/* A shipyard detail panel caches only a signed 16-bit barrel count.
   Expand it at formatting time, keeping the adjacent fields untouched. */
i32 panelSize(u8 *view) {
    i32 original=(int16_t)W(view,0xcec);
    u32 index=D(view,0xc84), count=W(FLEET,0xf4);
    if (!(enabled&CARGO) || index>=count || !P(FLEET,4)) return original;
    u8 *ship=P(FLEET,4)+index*SHIP_SIZE;
    if (!own(ship)) return original;
    if ((u32)original==D(ship,16)/200) return (i32)(expanded(ship)/200);
    u32 group=W(ship,8), native=0, total=0;
    if (!B(view,0xcdf) || group>=W(FLEET,0xf6) || !P(FLEET,8)) return original;
    index=W(P(FLEET,8)+60*group,10);
    for (u32 i=0;i<count && index<count;i++) {
        ship=P(FLEET,4)+index*SHIP_SIZE;
        native+=D(ship,16)/200;
        total+=capacity(ship)/200;
        index=W(ship,6);
    }
    return (int16_t)native==original?(i32)total:original;
}
static u32 ratio(u32 n,u32 multiplier,u32 divisor) {
    /* 614 * 14,000,000 can exceed 32 bits even on a single hulk. */
    u32 result,rem;
    __asm__("mull %3\n\tdivl %4" : "=&a"(result),"=&d"(rem)
            : "0"(n),"rm"(multiplier),"rm"(divisor) : "cc");
    return result;
}
/* The player's map search uses a half-width in both axes. Existing
   contacts use a separate, squared distance. Never change the fleet's
   shared thresholds, which are also used by AI and pursuit orders. */
u32 sightRange(const u8 *ship, u32 width, u32 first) {
    if (!own(ship)) return width;
    u32 factor=(enabled&SIGHT) ? values[SIGHT_X100] : 100;
    u32 range=(width*factor+50)/100;
    if (panel && first) {
        panel->sightBase=width;
        panel->sightRange=range;
        ++panel->sightScans;
    }
    return range;
}
u32 sightKeep(const u8 *ship, u32 squared, u32 distance2) {
    if (!(enabled&SIGHT) || !own(ship)) return squared;
    u32 factor=values[SIGHT_X100];
    /* 16-bit threshold times at most 100^2 fits the signed comparison.
       The intermediate numerator needs the full 64-bit product. */
    u32 limit=ratio(squared,factor*factor,10000);
    if (panel && distance2>squared && distance2<=limit) {
        panel->sightDistance2=distance2;
        ++panel->sightHeld;
    }
    return limit;
}
/* A zero return delegates to the native code. Only the map uses MAP_SPEED.
 * Combat still uses its own load and hull formula for an expanded hold.
 * Its speed multiplier is applied later, once, in battleTarget. */
u32 sailing(u8 *s, u32 combat) {
    if (!(enabled & (combat ? CARGO : (MAP_SPEED|CARGO))) || !own(s)) return 0;
    u32 maxHp=D(s,0x14), cap=expanded(s);
    if (!maxHp || !cap || maxHp>1000000) return 0;
    u32 hp=S(s,0x18)>0 ? D(s,0x18) : 0;
    u32 load=S(s,0x118)>0 ? D(s,0x118) : 0;
    if (hp>maxHp) hp=maxHp;
    if (load>cap) load=cap;
    u32 base=W(combat?0x67adc0:0x67366c,2*(B(s,0xe)&3));
    u32 floor=combat?166:204;
    u32 condition=combat ? 113+(179*hp/maxHp) : 165+(130*hp/maxHp);
    if (condition<floor) condition=floor;
    if (condition>256) condition=256;
    u32 raw=((base*(4096-ratio(load,614,cap))>>12)*condition)>>10;
    ++sailCalls;
    if (combat || !(enabled&MAP_SPEED)) return raw;
    u32 speed=faster(raw,values[MAP_BONUS]);
    if (panel) {
        panel->mapBase=raw; panel->mapSpeed=speed; ++panel->mapRuns;
    }
    return speed;
}
static BOOL readValues(void) {
    WCHAR buf[80];
    u32 count=FIELDS;
    DWORD len=GetPrivateProfileStringW(L"SinglePlayer",L"ValuesV20",L"",buf,COUNT(buf),config);
    if (!len) {
        count=SOLDIER_HIT;
        len=GetPrivateProfileStringW(L"SinglePlayer",L"ValuesV19",L"",buf,COUNT(buf),config);
    }
    if (!len) {
        count=STORE_X;
        len=GetPrivateProfileStringW(L"SinglePlayer",L"ValuesV18",L"",buf,COUNT(buf),config);
    }
    if (!len) {
        count=SIGHT_X100;
        len=GetPrivateProfileStringW(L"SinglePlayer",L"ValuesV17",L"",buf,COUNT(buf),config);
    }
    if (!len) {
        count=RELOAD_BONUS;
        len=GetPrivateProfileStringW(L"SinglePlayer",L"ValuesV16",L"",buf,COUNT(buf),config);
    }
    if (!len) {
        for (u32 i=0;i<FIELDS;i++) values[i]=defaults[i];
        return TRUE;
    }
    if (len>=COUNT(buf)-1) return FALSE;
    u32 next[FIELDS],pos=0;
    for (u32 i=count;i<FIELDS;i++) next[i]=defaults[i];
    for (u32 i=0;i<count;i++) {
        u32 start=pos,n=0;
        while (pos<len && buf[pos]>=L'0' && buf[pos]<=L'9') {
            /* The largest accepted value is nine digits. */
            if (pos-start==9) return FALSE;
            n=n*10+(buf[pos++]-L'0');
        }
        if (pos==start) return FALSE;
        if (i==SIGHT_X100) {
            if (!n || n>100) return FALSE;
            n*=100;
            if (pos<len && buf[pos]==L'.') {
                ++pos;
                if (pos==len || buf[pos]<'0' || buf[pos]>'9') return FALSE;
                for (u32 unit=10;unit && pos<len && buf[pos]>=L'0' && buf[pos]<=L'9';unit/=10)
                    n+=(buf[pos++]-L'0')*unit;
            }
        }
        if (n>maximum[i] || ((i==BATCHES || i==STORE_X) && !n)) return FALSE;
        if (i+1<count && (pos==len || buf[pos++]!=L',')) return FALSE;
        next[i]=n;
    }
    if (pos!=len) return FALSE;
    for (u32 i=0;i<FIELDS;i++) values[i]=next[i];
    return TRUE;
}
static void settings(void) {
    DWORD now=GetTickCount();
    if (!firstRead && (DWORD)(now-lastRead)<350) return;
    lastRead=now;
    firstRead=FALSE;
    if (config[0]) {
        UINT value=GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV20",ALL+1,config);
        if (value==ALL+1) {
            UINT old=GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV19",MORALE,config);
            if (old<MORALE) value=old|NEW20;
        }
        if (value==ALL+1) {
            UINT prev=GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV18",INSTANT,config);
            if (prev>=INSTANT) {
                prev=GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV17",SIGHT,config);
                if (prev>=SIGHT) {
                    prev=GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV14",RELOAD,config);
                    if (prev>=RELOAD) {
                        prev=GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV13",256,config);
                        if (prev>255)
                            prev=DEMOLISH | (GetPrivateProfileIntW(L"SinglePlayer",L"EnabledV12",127,config)&127);
                        prev|=PRODUCTION | NO_RENT;
                    }
                    prev|=RELOAD;
                }
                prev|=SIGHT;
            }
            value=prev|NEW19|NEW20;
        }
        BOOL valid=readValues();
        if (value<=ALL) enabled=value;
        /* Do not write unexpected defaults to a save on malformed input. */
        if (!valid) enabled&=~(MONEY|MAP_SPEED|BATTLE_SPEED|WEAPONS|PRODUCTION|RELOAD|SIGHT|STORAGE|DEFENSE);
        if (panel) {
            for (u32 i=0;i<STORE_X;i++) panel->applied[i]=values[i];
            panel->storageFactor=values[STORE_X];
            for (u32 i=SOLDIER_HIT;i<FIELDS;i++) panel->defense[i-SOLDIER_HIT]=values[i];
            panel->invalid=!valid;
        }
    }
}

/* Building links are indices in one town's pool. A merchant has separate
   lists for homes and businesses. Completed municipal buildings instead
   share a town list. Never grant the player ownership or edit an office. */
enum { TOWN_SIZE=0x9f8, MUNICIPAL=255, BUSINESS=4, HOUSING=21, WAREHOUSE=30 };
typedef struct {
    u32 town,owner,x,y,type,slot;
} Target;
static Target selected;
typedef void (__attribute__((thiscall)) *Method1)(u8 *,u32);
typedef void (__attribute__((thiscall)) *Method2)(u8 *,u32,u32);
typedef void (__attribute__((thiscall)) *Method4)(u8 *,u32,u32,u32,u32);
typedef void (__attribute__((thiscall)) *AuctionLookup)(u8 *,u32,u32,u32 *,u32 *);

/* The elected merchant belongs to the town, independently of the current
   camera, home town, player rank, warehouse ownership or battle side. */
static u8 *mayorTown(u32 id) {
    u8 *base=P(WORLD,0x68);
    if (!base || !player() || id>=D(WORLD,16)) return NULL;
    u8 *town=base+id*TOWN_SIZE;
    return B(town,0x2c0)==id && B(town,0x6f1)==D(LOCAL_ID,0) ? town : NULL;
}
static u32 rangeSquared(u32 base,u32 bonus) {
    u32 f=100+bonus;
    return ratio(base,f*f,10000);
}
static BOOL coast(const u8 *battle) {
    return (enabled&COAST) && battle && mayorTown(B(battle,0x1e98));
}
u32 coastRange(const u8 *battle) {
    return rangeSquared(720*720,coast(battle)?values[SEA_RANGE]:0);
}
/* The original shore battery loses power linearly up to 720. Normalize
   only the falloff input, after trajectory and lead have been calculated.
   Otherwise an extended shot could inflict negative damage. */
u32 coastFalloff(const u8 *battle,u32 distance) {
    if (!coast(battle) || !values[SEA_RANGE]) return distance;
    return (distance*100)/(100+values[SEA_RANGE]);
}
u32 coastDamage(const u8 *battle,u32 damage) {
    return coast(battle) ? faster(damage,values[SEA_HIT]) : damage;
}

/* The siege serializes the number and remaining HP of nearby towers in
   one DWORD. Its target array is sized from that count on load. Do not
   expand it or replace enemy targets. Find supporting towers outside the
   original gate radius for this volley only. The stock gate metric doubles
   the first axis and shifts the second by two tiles. */
typedef struct { u32 index, ready, slot; } Battery;
enum { DISPLAY_GUNS=256 };
static u32 support(const u8 *siege,const u8 *town,Battery *draw) {
    if (!(enabled&TOWERS) || !values[LAND_RANGE]) return 0;
    u32 g=B(siege,0x6d),n=W(town,0x776),i=W(town,0x768);
    const u8 *pool=P(town,0x75c);
    if (!pool || g>=3 || D(siege,0x244+4*g)>=n) return 0;
    const u8 *gate=pool+8*D(siege,0x244+4*g);
    u32 type=B(gate,3);
    if (type!=0x34 && type!=0x35 && type!=0x37 && type!=0x38) return 0;
    u32 limit=rangeSquared(72,values[LAND_RANGE]),count=0;
    for (u32 seen=0;i<n && seen<n;seen++) {
        const u8 *t=pool+i*8;
        if (!B(t,6) && (B(t,3)==0x32 || B(t,3)==0x33)) {
            i32 x=2*(B(gate,0)-B(t,0)),y=B(gate,1)-B(t,1)-2;
            u32 d=x*x+y*y;
            if (d>72 && d<=limit) {
                if (draw) {
                    if (count==DISPLAY_GUNS) break;
                    if (draw[count].slot!=i) draw[count].ready=0;
                    draw[count].index=count;
                    draw[count].slot=i;
                }
                ++count;
            }
        }
        if (W(t,4)==i) break;
        i=W(t,4);
    }
    return count;
}
/* City-view shots use a separate pixel range. The native drawing routine
   only needs a snapshot, and never receives extra records in the save pool.
   Its only write is the gun's cooldown. Bound visual effects separately. */
typedef void (__attribute__((thiscall)) *DrawBatteries)(u8 *);
void drawSupport(u8 *siege) {
    if (!(enabled&TOWERS) || !values[LAND_RANGE] || !B(siege,0x77)) return;
    u32 id=B(siege,0x5d3);
    const u8 *town=mayorTown(id);
    if (!town) return;
    static Battery guns[DISPLAY_GUNS];
    static u32 lastTown=255;
    if (lastTown!=id) {
        for (u32 i=0;i<COUNT(guns);i++) guns[i].ready=0;
        lastTown=id;
    }
    u32 n=support(siege,town,guns);
    if (!n) return;
    u32 view[0x630/4];
    for (u32 i=0;i<COUNT(view);i++) view[i]=D(siege,4*i);
    W(view,0x242)=(u16)n;
    P(view,0x250)=PTR(guns);
    ((DrawBatteries)0x62e970)(PTR(view));
}
u32 towerPixels(const u8 *siege) {
    return rangeSquared(840*840,(enabled&TOWERS) && mayorTown(B(siege,0x5d3)) ? values[LAND_RANGE] : 0);
}
/* At 629215 the game has finished accumulating only the four defending
   troop types. Add the difference for towers before the native code adds
   its own unmodified contribution. No attacker damage is in these slots. */
void siegeDamage(const u8 *siege,u8 *frame) {
    if (!(enabled&(GARRISON|TOWERS))) return;
    const u8 *town=mayorTown(B(siege,0x5d3));
    if (!town) return;
    if (enabled&GARRISON) {
        D(frame,0x44)=faster(D(frame,0x44),values[SOLDIER_HIT]);
        D(frame,0x1c)=faster(D(frame,0x1c),values[SOLDIER_HIT]);
        D(frame,0x54)=faster(D(frame,0x54),values[SOLDIER_HIT]);
    }
    if (enabled&TOWERS) {
        u32 offset=0x44, hit=82;
        if (W(siege,0x22e)) {offset=0x54;hit=23;}
        else if (W(frame,0x14)) {offset=0x1c;hit=116;}
        u32 normal=B(frame,0x20)*hit;
        u32 extra=faster(normal+support(siege,town,NULL)*hit,values[LAND_HIT])-normal;
        /* When ammunition is plentiful the native split can already have
           underflowed. Don't turn a huge unsigned hit into a small one by
           wrapping the result of the subsequent native addition. */
        u32 original=D(frame,offset)+normal;
        if (extra<=UINT32_MAX-original) D(frame,offset)+=extra;
    }
}
u32 pursuitHit(const u8 *siege,u32 damage) {
    return (enabled&GARRISON) && mayorTown(B(siege,0x5d3)) ? faster(damage,values[SOLDIER_HIT]) : damage;
}
u32 gateHit(const u8 *siege) {
    return (enabled&TOWERS) && mayorTown(B(siege,0x5d3)) ? faster(27,values[LAND_HIT]) : 27;
}

/* Daily office accounting. Only the over-capacity rent posting is skipped,
   never maintenance, workers, taxes, warehouse construction or rent income. */
static BOOL localOffice(const u8 *o) {
    u8 *base=P(WORLD,0x74);
    u32 delta=(u32)(uintptr_t)o-(u32)(uintptr_t)base;
    return base && delta<W(WORLD,8)*OFFICE_SIZE && !(delta%OFFICE_SIZE) &&
           W(o,0x2c4)==D(LOCAL_ID,0) && B(o,0x2c6)<D(WORLD,16) && player();
}
int waiveRent(u8 *o,u8 *m) {
    if (!(enabled&NO_RENT) || !localOffice(o) || m!=player()) return 0;
    if (panel) ++panel->rentWaivers;
    return 1;
}
u32 productionFactor(u8 *o) {
    return (enabled&PRODUCTION) && localOffice(o) ? values[BATCHES] : 1;
}

/* The daily dispatcher executes one native recipe per business type and
   office. At its cost call the first batch is already in stock. Run the
   remaining batches through exactly the same ingredient checks. A nested
   dispatch only needs the recipe, since costs are posted once per day.
   The game executes the entire transaction on its simulation thread. */
typedef void (__attribute__((thiscall)) *Produce)(u8 *,u8 *,u32 *);
typedef void (__attribute__((thiscall)) *Price)(u8 *,u8 *,u32,u32);
static u8 *extraRecipe;
static void recordOutput(u8 *o,u32 good,u32 quantity) {
    /* One 16-bit sample per day in the 8-day history. Stock is 32-bit. */
    u32 day=(D(WORLD,20)>>8)&7;
    W(o,0x13c+16*good+2*day)=(u16)(quantity>65535?65535:quantity);
}
void settleProduction(u8 *business,u8 *o,u32 first,u32 second) {
    static const u8 primary[]={9,2,3,12,5,0,1,11,8,4,16,14,7,18,19,15,17};
    if (extraRecipe==business) return;
    u32 kind=B(business,6);
    u32 batches=productionFactor(o);
    if (kind>=BUSINESS && kind<BUSINESS+COUNT(primary) &&
        batches>1 && B(business,7)==B(o,0x2c6)) {
        u32 a=primary[kind-BUSINESS],b=kind==5?10:kind==10?13:0;
        u32 prevA=D(o,4+4*a),prevB=D(o,4+4*b),flags=0;
        extraRecipe=business;
        for (u32 batch=1;batch<batches;batch++)
            ((Produce)0x4d3780)(business,o,&flags);
        extraRecipe=NULL;
        first+=D(o,4+4*a)-prevA;
        recordOutput(o,a,first);
        if (b) {
            second+=D(o,4+4*b)-prevB;
            recordOutput(o,b,second);
        }
        if (panel) ++panel->productionRuns;
    }
    ((Price)0x4d4400)(business,o,first,second);
}

static u16 *findLink(u8 *town,u16 *link,const Target *t) {
    u32 n=W(town,0x776);
    for (u32 i=0;i<n && *link<n;i++) {
        u8 *r=P(town,0x75c)+*link*8;
        if (B(r,0)==t->x && B(r,1)==t->y)
            return B(r,2)==t->owner && B(r,3)==t->type ? link : NULL;
        link=&W(r,4);
    }
    return NULL;
}
static u16 *targetLink(const Target *t) {
    if (!(enabled&DEMOLISH) || !player() || t->owner==D(LOCAL_ID,0) ||
        t->type<BUSINESS || t->type>=WAREHOUSE || t->town>=D(WORLD,16) ||
        !P(WORLD,0x68) || t->x>=255 || t->y>=255) return NULL;
    u8 *town=P(WORLD,0x68)+t->town*TOWN_SIZE;
    if (!P(town,0x75c)) return NULL;
    u16 *head=NULL;
    if (t->owner==MUNICIPAL) {
        head=&W(town,0x764);
    } else {
        u32 n=W(WORLD,8),idx=W(town,0x784);
        if (t->owner>=W(WORLD,10) || !P(WORLD,0x74)) return NULL;
        for (u32 i=0;i<n && idx<n;i++) {
            u8 *o=P(WORLD,0x74)+idx*OFFICE_SIZE;
            if (B(o,0x2c6)!=t->town) return NULL;
            if (W(o,0x2c4)==t->owner) {
                head=&W(o,t->type<HOUSING ? 0x2ce : 0x2d0);
                break;
            }
            idx=W(o,0x2ca);
        }
    }
    if (!head) return NULL;
    u16 *link=findLink(town,head,t);
    return link ? link : findLink(town,&W(town,0x762),t);
}
static BOOL sameView(u8 *view,u32 work) {
    u8 *xy=P(view,work?0x644:0x4b4);
    return xy && B(view,work?0x648:0x4ac)==selected.town &&
           B(view,work?0x63f:0x4ad)==selected.owner &&
           B(view,work?0x63e:0x4ae)==selected.type &&
           D(xy,0)==selected.x && D(xy,4)==selected.y;
}
void addDemolish(u8 *view,u8 *manager,u32 work) {
    u8 *xy=P(view,work?0x644:0x4b4);
    selected.slot=0xffff;
    settings();
    if (!xy || !manager || !(enabled&DEMOLISH) || !player()) return;
    selected.town=B(view,work?0x648:0x4ac);
    selected.owner=B(view,work?0x63f:0x4ad);
    selected.type=B(view,work?0x63e:0x4ae);
    selected.x=D(xy,0);
    selected.y=D(xy,4);
    if ((selected.type<HOUSING)!=work) return;
    u16 *link=targetLink(&selected);
    if (!link) return;
    selected.slot=*link;
    u8 *button=view+(work?0x27c:0xac);
    ((Method1)0x4b4e30)(manager,(u32)(uintptr_t)button);
    ((Method1)D(P(button,0),0xcc))(button,1);
    ((Method1)D(P(button,0),0x34))(button,1);
}
u32 allowDemolish(u8 *view,u32 work) {
    if (B(view,work?0x63f:0x4ad)==D(LOCAL_ID,0)) return 0xff;
    settings();
    return (enabled&DEMOLISH) && player() && selected.slot<0xffff &&
           sameView(view,work) ? 0xff : 0;
}
/* A single-player confirmation queues exactly five words. Keep the original
   owner in the low byte and tag ONLY orders from the new button. Unmodified
   game code ignores these out-of-range owner IDs. */
int prepareDemolish(u32 *q) {
    if (q[0]!=0x26 || q[2]==D(LOCAL_ID,0) || !player()) return 1;
    firstRead=TRUE;
    settings();
    if (q[1]!=selected.town || q[2]!=selected.owner || q[3]!=selected.x ||
        q[4]!=selected.y || selected.slot>=0xffff) return 0;
    u16 *link=targetLink(&selected);
    if (!link || *link!=selected.slot) return 0;
    q[2]|=(selected.slot<<16) | (selected.type<<8) | 0x8000;
    return 1;
}
int processDemolish(u32 *q) {
    if (q[0]!=0x26 || (q[2]&0xe000)!=0x8000) return 1;
    Target t={q[1],q[2]&255,q[3],q[4],(q[2]>>8)&31,q[2]>>16};
    u16 *link=targetLink(&t);
    if (!link || *link!=t.slot) return 0;
    if (t.owner!=MUNICIPAL) {
        /* Let the engine update the actual owner's office and production. */
        q[2]=t.owner;
        if (panel) ++panel->merchantOrders;
        return 1;
    }
    u8 *town=P(WORLD,0x68)+t.town*TOWN_SIZE;
    if ((B(town,0x2c8)&16) && (!P(town,0x80c) ||
        !(B(P(town,0x80c),t.x*D(town,0x7ac)+t.y)&128))) return 0;
    u32 item=~0u,auction=~0u;
    ((AuctionLookup)0x4dafe0)(PTR(0x6dd73c),t.town,t.slot,&item,&auction);
    if (auction!=~0u) return 0;
    /* A municipal building has no merchant office. Unlink just this slot,
       then use the engine's map, footprint and free-list routines. */
    u8 *r=P(town,0x75c)+8*t.slot;
    *link=W(r,4);
    W(r,4)=0xffff;
    u8 *map=P(0x6e51ac,0);
    if (map && D(map,0xc324)==t.town) ((Method2)0x599040)(map,t.x,t.y);
    ((Method4)0x4facd0)(town+0x7a4,t.x,t.y,t.type,B(r,7));
    ((Method1)0x51f050)(town,t.slot);
    if (panel) ++panel->townRemoved;
    return 0;
}
/* Real storage remains a 16-bit count of lasts. Presentation and rent
   consume an expanded value, never the underlying building count. */
static u32 storeFactor(void) {
    return (enabled&STORAGE) ? values[STORE_X] : 1;
}
static u32 storageLasts(const u8 *o,u32 offset) {
    u32 raw=W(o,offset);
    return (enabled&STORAGE) && localOffice(o) ? raw*storeFactor() : raw;
}
enum { MAX_RAW_LASTS=0x7fffffff/2000 };
u32 storageRead(const u8 *o,u32 purpose) {
    u32 effective=storageLasts(o,purpose==2 ? 0x2ee : 0x2ec);
    /* The order engine and trading screen multiply by 2000 in signed
       registers. More than INT_MAX game units cannot be transferred. */
    return purpose==0 && effective>MAX_RAW_LASTS ? MAX_RAW_LASTS : effective;
}
u32 storageLabel(const u8 *view,u32 barrels) {
    if (!(enabled&STORAGE) || barrels!=MAX_RAW_LASTS*10u) return barrels;
    u8 *m=player(),*base=P(WORLD,0x74);
    if (!m || !base) return barrels;
    u32 j=W(m,12),n=W(WORLD,8);
    for (u32 i=0;i<D(WORLD,16) && j<n;i++) {
        u8 *o=base+j*OFFICE_SIZE;
        if (!localOffice(o)) break;
        if (B(o,0x2c6)==W(view,0xf8)) return storageLasts(o,0x2ec)*10u;
        j=W(o,0x2c8);
    }
    return barrels;
}
u32 perWarehouse(const u8 *view) {
    u32 raw=B(0x6734e5,0);
    if (!(enabled&STORAGE) || !player()) return raw;
    const u8 *r=P(view,0x1b8);
    return r && B(r,3)==WAREHOUSE && B(r,2)==D(LOCAL_ID,0) ? raw*storeFactor() : raw;
}

/* The public reputation queries are signed 16-bit. The world score
   includes town 0, so don't write inflated local floats back to saves. */
int maxRep(const u8 *m) {
    return (enabled&REPUTATION) && m && m==player();
}
u32 repBits(const u8 *m,u32 town) {
    if (town<D(WORLD,16) && maxRep(m)) return 0x46fffe00u; /* 32767.0f */
    return D(m,0x2fc+town*4);
}

/* Only reached after the game accepted a human ballot. Reassign both
   announced and pending votes, keeping abstentions and the meeting clock.
   No persistent task pointers, no interference when a player skips a vote. */
void ballot(u8 *task,const u32 *order,u32 kind) {
    if (!(enabled&VOTES) || !player() || order[1]!=D(LOCAL_ID,0) ||
        W(task,6)!=kind) return;
    u32 choice=order[kind==0x2e ? 3 : 2], count=kind==0x20 ? 4 : 2;
    if (choice>=count || (kind==0x2e && (order[2]>=D(WORLD,16) || B(task,12)!=order[2]))) return;
    u8 *votes=task+(kind==0x20 ? 12 : kind==0x21 ? 18 : 16);
    u8 *pending=task+(kind==0x20 ? 16 : kind==0x21 ? 16 : 14);
    u32 cast=0,left=0;
    for (u32 i=0;i<count;i++) {
        cast+=votes[i]; left+=pending[i];
        votes[i]=0; pending[i]=0;
    }
    /* A single candidate's tally occupies one byte. Avoid wrapping in
       either the final addition or the animated transfer of pending votes. */
    if (cast>255) cast=255;
    if (left>255-cast) left=255-cast;
    votes[choice]=(u8)cast;
    pending[choice]=(u8)left;
    if (panel) {
        ++panel->ballots;
        panel->lastVote=(kind<<8)|choice;
    }
}

typedef u32 (__attribute__((thiscall)) *ShipMaximum)(u8 *);
typedef void (__attribute__((thiscall)) *MapProgress)(u8 *,u32,u32,u32,u32,u32);
/* Morale is a signed fixed-point WORD. The face and departure checks
   read its high byte. Notify both the ship and its convoy on changes. */
static void happyCrew(u8 *s) {
    if (W(s,0x3e)!=0x700) {
        W(s,0x3e)=0x700;
        ((Method1)0x517770)(s,0x200);
    }
}
int holdMorale(u8 *s) {
    if (!(enabled&MORALE) || !own(s) || !D(s,0x14) || S(s,0x18)<=0) return 0;
    happyCrew(s);
    return 1;
}
static u32 staff(u8 *s) {
    /* Same full complement as the tavern. Uses hull type, upgrades and
       original hold. Never multiply sailors by the cargo modifier. */
    u32 full=((ShipMaximum)0x5185c0)(s);
    if (!full || full>65535) return 0;
    if ((enabled&CREW) && W(s,0x40)!=full) {
        W(s,0x40)=(u16)full;
        ((Method1)0x517770)(s,2); /* notify the ship and its convoy */
        if (panel) ++panel->staffed;
    }
    return full;
}
static void finishOffice(u8 *o,u8 *town) {
    if (!W(o,0x2f0) || W(o,0x2ee)<50 || W(o,0x2ec)>65535-50) return;
    /* This timer is separate from the town's common building queue. */
    W(o,0x2f0)=0;
    W(o,0x2ec)+=50;
    W(o,0x2ee)-=50;
    u8 *map=P(0x6e51ac,0);
    if (map && D(map,0xc324)==B(o,0x2c6) && !W(o,0x2d6)) {
        u32 days=B(0x672a48,0);
        ((MapProgress)0x5891c0)(map,B(town,0x802),B(town,0x803),days,days,0);
    }
    if (panel) ++panel->officesBuilt;
}
static void finishProjects(u8 *o) {
    u8 *base=P(WORLD,0x68);
    if (!base || !localOffice(o)) return;
    u8 *town=base+B(o,0x2c6)*TOWN_SIZE;
    if (B(town,0x2c0)!=B(o,0x2c6)) return;
    finishOffice(o,town);
    u32 n=W(town,0x776);
    u8 *pool=P(town,0x75c);
    if (!pool || !n) return;
    u16 *head=&W(town,0x762), *link=head;
    for (u32 visited=0;visited<n && *link<n;visited++) {
        u16 slot=*link;
        u8 *r=pool+8*slot;
        u16 next=W(r,4);
        if (next==slot) break;
        u32 kind=B(r,3);
        if (B(r,2)!=D(LOCAL_ID,0) || kind<BUSINESS || kind>WAREHOUSE ||
            ((B(town,0x2c8)&16) && (!P(town,0x80c) ||
            !(B(P(town,0x80c),B(r,0)*D(town,0x7ac)+B(r,1))&128)))) {
            link=&W(r,4);
            continue;
        }
        /* Give this player's item a single unit of work at the front.
           Exactly that unit is consumed by the game's completion routine,
           which relinks the building, recalculates its office and notifies
           the map. Neighbouring projects keep their progress and order. */
        u16 first=*head;
        u8 remaining=B(r,6);
        if (link!=head) {
            *link=next;
            W(r,4)=first;
            *head=slot;
        }
        B(r,6)=1;
        ((Method1)0x51ff30)(town,1);
        if (pool!=P(town,0x75c)) break;
        if (*head==slot) {
            B(r,6)=remaining;
            *head=first;
            W(r,4)=next;
            *link=slot;
            break;
        }
        if (panel) ++panel->buildings;
    }
}

/* The reported usage includes contracts and the four hand weapons. */
static u32 occupied(const u8 *o) {
    u32 total=S(o,0x2e8)>0 ? D(o,0x2e8) : 0;
    for (u32 i=0;i<24;i++) {
        i32 amount=S(o,4+i*4);
        if (amount>0) {
            if ((u32)amount>0xffffffffu-total) return 0xffffffffu;
            total+=(u32)amount;
        }
    }
    return total;
}
static void stock(u8 *o) {
    /* Use the unit displayed for each good: 1 barrel or 1 last (10 barrels).
       Do not increase the office's real capacity or change its contracts. */
    if (enabled&GOODS) {
        for (u32 i=0;i<20;i++)
            D(o,4+i*4)=GOODS_COUNT*(B(0x672c14,i) ? 200u : 2000u);
    }
    if (enabled&WEAPONS) {
        u32 count=values[ARMS];
        for (int i=20;i<24;i++) D(o,4+i*4)=count*10u;
        for (int i=0;i<6;i++) D(o,0x124+i*4)=count*W(0x672cb4,i*2);
        D(o,0x2bc)=count;
    }
}
void refresh(void) {
    settings();
    u8 *m=player();
    if (!m) {
        if (panel) {panel->active=0; panel->mask=enabled;}
        return;
    }
    u32 id=D(LOCAL_ID,0), towns=D(WORLD,16), count=0, shops=0;
    u8 *first=NULL,*office=NULL;
    u32 firstFull=0;
    if (enabled&MONEY) D(m,0)=values[CASH];
    /* Follow only this merchant's linked lists, checking ownership again.
       Bounds protect against loops and sentinel indices. */
    u32 n=W(WORLD,8), index=W(m,12);
    u8 *offices=P(WORLD,0x74);
    while (offices && index<n && shops<towns) {
        u8 *o=offices+index*OFFICE_SIZE;
        if (W(o,0x2c4)!=id || B(o,0x2c6)>=towns) break;
        if (!shops) office=o;
        ++shops;
        if (enabled&INSTANT) finishProjects(o);
        stock(o);
        index=W(o,0x2c8);
    }
    n=W(FLEET,0xf4); index=W(m,14);
    u8 *ships=P(FLEET,4);
    for (u32 seen=0;ships && index<n && seen<n;seen++) {
        u8 *s=ships+index*SHIP_SIZE;
        if (B(s,0)!=id) break;
        index=W(s,4);
        u16 state=W(s,0x134);
        if (state==0x0e || state==0x11 || state==0xff || !D(s,0x14)) continue;
        if ((enabled&MORALE) && S(s,0x18)>0) happyCrew(s);
        /* Keep construction and shipyard work under the shipyard's control. */
        if (state>=4 && state<=7) continue;
        if ((enabled&CREW) && S(s,0x18)>0) {
            u32 full=staff(s);
            if (!count) firstFull=full;
        }
        if (!count) first=s;
        ++count;
        if ((enabled&HULL) && S(s,0x18)>0 && D(s,0x18)<D(s,0x14)) {
            D(s,0x18)=D(s,0x14);
            W(s,0x3c)|=0x100;
        }
    }
    if (panel) {
        panel->mask=enabled; panel->ships=count; panel->offices=shops;
        panel->cash=D(m,0); panel->firstBase=first?D(first,0x10)/200:0;
        panel->firstMax=first?expanded(first)/200:0;
        u32 used=office?occupied(office):0;
        panel->stock=used/200+(used%200!=0);
        panel->storageLimit=office?storageLasts(office,0x2ec)*10u:0;
        panel->towns=towns;
        u32 mayors=0;
        for (u32 i=0;i<towns;i++) if (mayorTown(i)) ++mayors;
        panel->mayorTowns=mayors;
        panel->firstMorale=first?W(first,0x3e):0;
        panel->firstFull=firstFull;
        panel->firstCrew=first?W(first,0x40):0;
        panel->worldRep=maxRep(m)?32767:0;
        panel->arms=office?D(office,0x2bc):0; panel->ticks=D(WORLD,20);
        panel->player=id; panel->shipHp=first ? D(first,0x18)*100/D(first,0x14) : 0;
        panel->friendlyHits=avoided; panel->movement=sailCalls; panel->boostedSteps=boosts;
        panel->active=1; ++panel->generation;
    }
}

#define SITE(name,address,size,check) extern void name(void);
#include "sites.inc"
#undef SITE
typedef struct { u32 address, size, check; void (*target)(void); } Site;
static const Site sites[]={
#define SITE(name,address,size,check) {address,size,check,name},
#include "sites.inc"
#undef SITE
};
static u32 fingerprint(u32 a,u32 n) {
    u32 h=2166136261u;
    for (u32 i=0;i<n;i++) h=(h^B(a,i))*16777619u;
    return h;
}
static BOOL version(void) {
    HMODULE exe=GetModuleHandleW(NULL);
    if (PTR(exe)!=PTR(0x400000) || exe!=GetModuleHandleW(L"Patrician3.exe")) return FALSE;
    const IMAGE_DOS_HEADER *dos=(const IMAGE_DOS_HEADER*)exe;
    if (dos->e_magic!=IMAGE_DOS_SIGNATURE || (u32)dos->e_lfanew>0x800) return FALSE;
    const IMAGE_NT_HEADERS32 *pe=(const IMAGE_NT_HEADERS32*)(PTR(exe)+dos->e_lfanew);
    if (pe->Signature!=IMAGE_NT_SIGNATURE || pe->FileHeader.Machine!=IMAGE_FILE_MACHINE_I386 ||
        pe->FileHeader.TimeDateStamp!=0x3f544d3c || pe->OptionalHeader.SizeOfImage!=0x34f000 ||
        pe->OptionalHeader.Magic!=IMAGE_NT_OPTIONAL_HDR32_MAGIC) return FALSE;
    for (u32 i=0;i<COUNT(sites);i++) {
        const Site *s=sites+i;
        if (s->size<5 || fingerprint(s->address-4,s->size+12)!=s->check) return FALSE;
    }
    return TRUE;
}
static BOOL install(HMODULE module) {
    u32 pages[COUNT(sites)], used=0, ready=0;
    DWORD old[COUNT(sites)];
    for (u32 i=0;i<COUNT(sites);i++) {
        u32 page=sites[i].address&~4095u, j;
        if ((sites[i].address+sites[i].size-1)/4096!=page/4096) return FALSE;
        for (j=0;j<used && pages[j]!=page;j++) {}
        if (j==used) pages[used++]=page;
    }
    HMODULE keep;
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_PIN,
                            (LPCWSTR)module,&keep)) return FALSE;
    for (;ready<used;ready++)
        if (!VirtualProtect(PTR(pages[ready]),4096,PAGE_EXECUTE_READWRITE,&old[ready])) break;
    BOOL ok=(ready==used);
    if (ok) {
        for (u32 i=0;i<COUNT(sites);i++) {
            u32 a=sites[i].address;
            B(a,0)=0xe9;
            D(a,1)=(u32)(uintptr_t)sites[i].target-a-5;
            for (u32 j=5;j<sites[i].size;j++) B(a,j)=0x90;
        }
        for (u32 j=0;j<used;j++) FlushInstructionCache(GetCurrentProcess(),PTR(pages[j]),4096);
    }
    while (ready) {
        DWORD discard;
        --ready;
        VirtualProtect(PTR(pages[ready]),4096,old[ready],&discard);
    }
    return ok;
}
static void setup(void) {
    u32 len=GetModuleFileNameW(NULL,config,COUNT(config));
    static const WCHAR file[]=L"P3Trainer.ini";
    if (!len || len>=COUNT(config)) {config[0]=0;return;}
    while (len && config[len-1]!=L'\\') --len;
    if (!len || len+COUNT(file)>COUNT(config)) {config[0]=0;return;}
    for (u32 i=0;i<COUNT(file);i++) config[len+i]=file[i];
    mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,NULL,PAGE_READWRITE,0,sizeof(Status),
                              L"Local\\P3Trainer_33570_Status_v1");
    if (mapping) panel=MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,sizeof(Status));
    if (panel) {
        panel->format=0x50335431; panel->installed=0; panel->active=0;
        panel->mask=0; panel->generation=0;
        panel->revision=11; panel->storageLimit=0; panel->boostedSteps=0;
        panel->invalid=0;
        panel->townRemoved=0; panel->merchantOrders=0;
        panel->productionRuns=0; panel->rentWaivers=0;
        panel->mapRuns=0; panel->mapBase=0; panel->mapSpeed=0;
        panel->battleRuns=0; panel->battleBase=0; panel->battleMax=0;
        panel->reloadStarts=0; panel->reloadReady=0; panel->reloadTicks=0; panel->reloadSide=0;
        panel->sightScans=0; panel->sightBase=0; panel->sightRange=0;
        panel->sightHeld=0; panel->sightDistance2=0;
        panel->staffed=0; panel->buildings=0; panel->officesBuilt=0; panel->ballots=0;
        panel->lastVote=0; panel->worldRep=0;
    }
}
DWORD _tls_index;
BOOL WINAPI _DllMainCRTStartup(HINSTANCE module,DWORD reason,void *reserved) {
    (void)reserved;
    if (reason==DLL_PROCESS_ATTACH && PTR(GetModuleHandleW(NULL))==PTR(0x400000) &&
        GetModuleHandleW(L"Patrician3.exe")==GetModuleHandleW(NULL)) {
        setup();
        u32 result=!version() ? 2 : !config[0] || !install(module) ? 3 : 1;
        if (panel) panel->installed=result;
    }
    return TRUE;
}
