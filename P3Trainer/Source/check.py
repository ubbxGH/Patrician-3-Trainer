"""Offline tests for the compiled Steam ASI. No running game or save required."""
from pathlib import Path
import sys, struct, re
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32
from unicorn.x86_const import *

SRC=Path(__file__).resolve().parent
ASI=Path(sys.argv[1]) if len(sys.argv)>1 else SRC.parents[1]/'Win32'/'P3Trainer.asi'
p=pefile.PE(str(ASI))
image=p.get_memory_mapped_image()
base=p.OPTIONAL_HEADER.ImageBase
sites={}
table=image.index(struct.pack('<II',0x530ea9,10))
for n,line in enumerate((SRC/'sites.inc').read_text().splitlines()):
    label,addr,size,check=re.match(r'SITE\((.+),(.+),(.+),(.+)u\)',line).groups()
    a,k,h,entry=struct.unpack_from('<IIII',image,table+16*n)
    assert (a,k,h)==(int(addr,0),int(size),int(check,0))
    sites[label]=a,k,entry

W=0x6de4a0
F=0x6dd7a0
M=0x810000
O=0x820000
S=0x830000
A=0x840000
ST=0x888000
END=0x8a0000
STATUS=0x8b0000
REG=[UC_X86_REG_EAX,UC_X86_REG_ECX,UC_X86_REG_EDX,UC_X86_REG_EBX,
     UC_X86_REG_EBP,UC_X86_REG_ESI,UC_X86_REG_EDI]
def read(a,n=4):
    return int.from_bytes(uc.mem_read(a,n),'little')
def put(a,v,n=4):
    uc.mem_write(a,(v%(1<<(n*8))).to_bytes(n,'little'))
def code(data):
    return struct.pack('<I',data&0xffffffff)
def stub(name,v,k):
    addr=imports[name]
    uc.mem_write(addr,b'\xb8'+code(v)+b'\xc2'+struct.pack('<H',4*k))
    uc.ctl_remove_cache(addr,addr+16)
def initialize(engine=None,fail=False):
    global uc,imports
    uc=Uc(UC_ARCH_X86,UC_MODE_32)
    uc.mem_map(base,(p.OPTIONAL_HEADER.SizeOfImage+4095)&~4095)
    uc.mem_write(base,image)
    uc.mem_map(0x400000,0x500000)
    uc.mem_map(0,0x1000)
    uc.mem_write(0x400000,b'MZ')
    put(0x40003c,0xe0)
    put(0x4000e0,0x4550)
    put(0x4000e4,0x14c,2)
    put(0x4000e8,0x3f544d3c)
    put(0x4000f8,0x10b,2)
    put(0x400130,0x34f000)
    if engine: uc.mem_write(0x401000,engine)
    imports={}
    for j,e in enumerate(p.DIRECTORY_ENTRY_IMPORT[0].imports):
        name=e.name.decode()
        imports[name]=0x890000+j*0x40
        put(e.address,imports[name])
    for name,v,k in [('GetModuleHandleW',0x400000,1),('GetModuleHandleExW',1,3),
            ('CreateFileMappingW',100,6),('MapViewOfFile',STATUS,5),
            ('VirtualProtect',0 if fail else 1,4),('FlushInstructionCache',1,3),
            ('GetCurrentProcess',1,0),('GetTickCount',1000,0),
            ('GetPrivateProfileIntW',127,4),('GetPrivateProfileStringW',0,6)]:
        stub(name,v,k)
    # Return a mock path for GetModuleFileNameW.
    uc.mem_write(imports['GetModuleFileNameW'],bytes.fromhex(
        '8b442408 c70043003a00 c740045c004100 b804000000 c20c00'))
    uc.reg_write(UC_X86_REG_ESP,ST)
    uc.mem_write(ST,code(END)+code(base)+code(1)+code(0))
    uc.emu_start(base+p.OPTIONAL_HEADER.AddressOfEntryPoint,END,count=80000)
    assert uc.reg_read(UC_X86_REG_EIP)==END and read(STATUS)==0x50335431
    assert read(STATUS+4)==(2 if not engine else 3 if fail else 1),read(STATUS+4)
    for a,k,entry in sites.values():
        if engine and not fail: assert read(a,1)==0xe9 and a+5+read(a+1)==entry
        elif engine: assert bytes(uc.mem_read(a,k))==engine[a-0x401000:a-0x401000+k]
    if not engine:
        uc.mem_write(0x5185c0,bytes.fromhex('b814000000 c3'))
        uc.mem_write(0x517770,bytes.fromhex('c20400'))
    put(0x6df2f0,0x12)
    put(0x6dfc14,1)
    put(W+8,4,2); put(W+10,3,2);put(W+16,24)
    put(W+0x78,M);put(W+0x74,O)
    put(F+4,S);put(F+0xf4,4,2)
    uc.mem_write(0x672c14,bytes(int(j not in [0,1,2,11,14,16,17,19]) for j in range(20)))
    uc.mem_write(0x672cb4,struct.pack('<6H',1000,1000,2000,2000,2000,1000))
    uc.mem_write(0x67366c,struct.pack('<4H',635,693,520,578))
    uc.mem_write(0x67adc0,struct.pack('<4H',693,693,578,578))
    for j in range(4):
        s=S+j*384
        o=O+j*1100
        put(s,j%2,1); put(s+4,j+2 if j<2 else 65535,2)
        put(s+0x10,30000);put(s+0x14,42000);put(s+0x18,20000)
        put(s+0x42,0xffff,2);put(s+0x134,0xf,2)
        put(o+0x2c4,j%2,2);put(o+0x2c6,j,1);put(o+0x2c8,j+2 if j<2 else 65535,2)
        put(o+0x2ec,250 if j==3 else 50,2)
    for j in range(3):
        m=M+j*0x650
        put(m,275);put(m+8,j!=1,2);put(m+12,j,2);put(m+14,j,2)
    put(A+4,1);put(A+0x12c,A+0x500);put(A+0x128,0,2)
    put(A+0x504,A+0x800);put(A+0x800,A+0x200);put(A+0x204,2)
def run(label,regs=None,finish=None,stack=0):
    a,k,entry=sites[label]
    if finish is None:finish=a+k
    for reg in REG:uc.reg_write(reg,0)
    for key,v in (regs or {}).items():uc.reg_write(REG['acdbpsi'.index(key)],v)
    uc.reg_write(UC_X86_REG_ESP,ST)
    put(ST,END)
    uc.emu_start(entry,finish,count=25000)
    assert uc.reg_read(UC_X86_REG_EIP)==finish,(label,hex(uc.reg_read(UC_X86_REG_EIP)))
    assert uc.reg_read(UC_X86_REG_ESP)==ST+stack,label
    return tuple(uc.reg_read(reg) for reg in REG)
clock=2000
def setmode(value,expected=None):
    global clock
    clock+=1000
    stub('GetTickCount',clock,0)
    stub('GetPrivateProfileIntW',value,4)
    run('afterQueue')
    assert read(STATUS+12)==(value if expected is None else expected)

def set_values(text, version=18):
    # Emulate the wide profile API, including its terminator and truncation.
    data=(text[:79]+'\0').encode('utf-16-le')
    source=0x8c0000
    uc.mem_write(source,data)
    addr=imports['GetPrivateProfileStringW']
    # A legacy INI has no key newer than the supplied version.
    prefix=b'' if version==20 else (bytes.fromhex('8b442408 80780e31 7706 807810')+
           bytes([ord(str(version)[-1])])+bytes.fromhex('7605 31c0 c21800'))
    uc.mem_write(addr,prefix+bytes.fromhex('5657 8b7c2418 be')+code(source)+b'\xb9'+code(len(data))+
                 bytes.fromhex('fc f3a4 5f5e b8')+code(len(data)//2-1)+bytes.fromhex('c21800'))
    uc.ctl_remove_cache(addr,addr+48)

def applied():
    return tuple(read(STATUS+120+4*i) for i in range(8))

def check_stock(o):
    wares=[read(o+4+i*4) for i in range(20)]
    assert sum(wares)==92000*200
    for i,v in enumerate(wares):
        assert v==1000*(200 if read(0x672c14+i,1) else 2000)
    return wares

def check_accel():
    tested=0
    for mode in (0,8,63,64,72,127):
        setmode(mode)
        for idx in (0,1,2,3,4,0xffff):
            put(A+4,idx)
            for label,step in [('riseNormal',377),('riseFast',6032)]:
                # The game branches here only when target - current > step.
                for gap in (step+1,2*step-1,2*step,2*step+1,180000):
                    start=32765
                    val=start+(min(gap,2*step) if idx in (1,3) and mode&64 else step)
                    if label=='riseNormal':
                        regs=run(label,{'a':A+4,'c':start,'d':gap})
                        assert regs[:3]==(A+4,val,gap)
                    else:
                        regs=run(label,{'a':start,'c':gap,'d':A+4})
                        assert regs[:3]==(val,gap,A+4)
                    tested+=1
    put(A+4,1)
    run('afterQueue')
    assert read(STATUS+76)==60
    return tested

def check_limits():
    frame=A+0x4000
    tested=changed=0
    for mode in (0,4,8,12,64,68,72,76,1007,1023):
        setmode(mode)
        for mp in (0,4,8,12):
            put(0x6df2f0,0x12|mp)
            for idx in (0,1,2,3,4,0xffff,None):
                motion=A+4 if idx is not None else 0
                put(frame-0x3c,motion)
                if motion:put(motion,idx)
                for target in (0,1,377,6032,70001,173*820,0x55555555,0xffffffff):
                    expected=target
                    if not mp and mode&64 and idx in (1,3) and 0<target<0x55555555:
                        expected=(3*target+1)//2
                        changed+=1
                    regs=run('battleLimit',{'p':frame,'a':target,'c':111,'d':222,'s':333})
                    assert regs==(expected,111,222,0,frame,333,0)
                    assert read(frame-0x28)==expected
                    assert bool(uc.reg_read(UC_X86_REG_EFLAGS)&64)==(motion==0)
                    assert read(STATUS+108)==changed
                    if expected!=target:
                        assert (read(STATUS+112),read(STATUS+116))==(target,expected)
                    tested+=1
        put(0x6df2f0,0x12)
    put(A+4,1)
    return tested

def check():
    s=S+384
    m=M+0x650
    foreign=[bytes(uc.mem_read(a,n)) for a,n in [(S,384),(O,1100),(M,0x650)]]
    setmode(127)
    assert read(m)==5000000 and read(STATUS+16)==2 and read(STATUS+20)==2
    for j in [1,3]:
        o=O+1100*j
        assert read(S+384*j+0x18)==42000
        check_stock(o)
        assert all(read(o+4+4*i)==200*10 for i in range(20,24))
        for i,v in enumerate([1000,1000,2000,2000,2000,1000]):
            assert read(o+0x124+4*i)==200*v
        assert read(o+0x2bc)==200
    assert foreign==[bytes(uc.mem_read(a,n)) for a,n in [(S,384),(O,1100),(M,0x650)]]
    first=O+1100
    assert read(STATUS+68)==11 and read(STATUS+72)==500 and read(STATUS+36)==92040
    assert applied()==(5000000,100,100,50,200,10,100,200) and not read(STATUS+152)
    assert read(STATUS+40)==200 and read(STATUS+24)==5000000
    original=check_stock(first)
    put(m,1);put(O+1104,0);put(O+1100+0x2bc,1)
    run('afterCommand')
    assert read(m)==5000000 and check_stock(first)==original and read(O+1100+0x2bc)==200
    put(m,9000000);put(first+4,2000001);put(first+0x2bc,999)
    run('afterCommand')
    assert read(m)==5000000 and check_stock(first)==original and read(first+0x2bc)==200
    for limit in [250,450,50,65535,50]:
        put(first+0x2ec,limit,2)
        put(first+0x2ee,200,2) # construction is not usable capacity
        for extra in (0,2000,18600,60000,100000,0):
            put(first+0x2e8,extra)
            run('afterCommand')
            check_stock(first)
            assert read(STATUS+72)==limit*10
            assert read(STATUS+36)==92040+extra//200
            assert read(first+0x2e8)==extra
            assert read(first+0x2ec,2)==limit
            assert check_stock(O+3300)
    assert check_stock(first)==original
    acceleration_cases=check_accel()
    for _ in range(10):
        assert run('available',{'s':s})[1]==3000000 and read(s+16)==30000
    assert run('available',{'s':S})[1]==30000
    for label in ('shipOffice','shipWeapons'):
        run(label,{'a':s,'s':A+0x1000})
        assert read(A+0x1734)==3000000
        run(label,{'a':S,'s':A+0x1000})
        assert read(A+0x1734)==30000
    assert run('shipTransfers',{'c':s})[2]==3000000
    # A mixed-size convoy exceeds the 16-bit count in the shipyard view.
    g=A+0x3000
    view=A+0x1000
    other=S+3*384
    put(F+8,g);put(F+0xf6,1,2);put(g,1,1);put(g+10,1,2)
    put(s+6,3,2);put(s+8,0,2);put(other+6,65535,2);put(other+16,140000)
    put(view+0xc84,1);put(view+0xcec,850,2);put(view+0xcdf,1,1)
    for mask in [0,63,0,63]:
        setmode(mask)
        expected=850*(100 if mask else 1)
        assert run('yardPanel',{'s':view})[2]==expected
        assert run('yardDetails',{'s':view})[0]==expected
        assert read(s+16)==30000 and read(other+16)==140000
    put(s+0x18,30000);put(other+0x18,17000);put(other+0x134,4,2)
    setmode(2)
    assert read(s+0x18)==42000 and read(other+0x18)==17000
    put(other+0x134,0xf,2);setmode(63)
    assert read(other+0x18)==42000
    assert run('projectile',{'c':A},END,16)[0]==0
    run('projectile',{'c':A+0x200},stack=-8)
    assert run('boardLosses',{'s':A,'i':20,'d':10})[2::4]==(0,20)
    put(A+4,2);put(A+0x204,1)
    assert run('boardLosses',{'s':A,'i':20,'d':10})[2::4]==(10,0)
    put(A+4,1);put(A+0x204,2)
    for label,reg,target in [('stormA','c',0x4e6ce2),('stormB','s',0x4e6e52),
        ('stormC','s',0x4e707a),('wear','s',0x516cf9),('groupWear','s',0x502261),
        ('remoteA','a',0x502f37),('remoteB','c',0x5030b5),('remoteC','s',0x50320d),
        ('seaA','i',0x5056a7),('seaB','a',0x50556b),('seaC','i',0x50560f),
        ('seaD','a',0x5055fc),('seaE','i',0x505941),('seaF','a',0x5057ff),
        ('seaG','i',0x5058a9),('seaH','a',0x505896)]:
        run(label,{reg:s},target)
        run(label,{reg:S})
    put(m,23);put(O+1104,42);put(O+1100+0x2bc,3)
    setmode(0);run('projectile',{'c':A},stack=-8)
    assert read(m)==23 and read(O+1104)==42 and read(O+1100+0x2bc)==3
    assert run('available',{'s':s})[1]==30000
    for i in range(20,24):put(first+4+4*i,0)
    setmode(16)
    assert sum(check_stock(first))==92000*200 and read(first+0x2bc)==3
    assert read(first+4+4*20)==0
    put(O+1104,400);setmode(32);assert read(O+1104)==400 and read(O+1100+0x2bc)==200
    for flag in [4,8,12]:
        put(0x6df2f0,flag|0x10);setmode(127)
        assert run('riseNormal',{'a':A+4,'c':42,'d':1000})[1]==419
        assert run('riseFast',{'a':42,'c':40000,'d':A+4})[0]==6074
        assert read(m)==23 and read(O+1104)==400
        assert run('available',{'s':s})[1]==30000
        run('navigation',{'c':s});run('segment',{'s':s});run('eta',{'c':s})
        run('battleSpeed',{'s':s});run('projectile',{'c':A},stack=-8)
    put(0x6df2f0,0x12)
    setmode(127)
    assert read(m)==5000000
    limit_cases=check_limits()
    tests=map_calls=0
    for mode in (0,4,8,12,64,68,72,76,1007,1023):
        setmode(mode)
        # All four entry points must fall through for other merchants.
        for label,reg in [('navigation','c'),('eta','c'),('segment','s'),('battleSpeed','s')]:
            run(label,{reg:S})
        for battle,bases in enumerate([(635,693,520,578),(693,693,578,578)]):
            for typ,b in enumerate(bases):
                put(s+14,typ,1)
                cap0=[50000,70000,110000,140000][typ]
                cap=cap0*(100 if mode&4 else 1)
                put(s+16,cap0);put(s+20,100000)
                for hp in [1,25000,50000,70000,100000]:
                    put(s+24,hp)
                    for load in (0,200,cap//2,cap-200,cap):
                        put(s+0x118,load)
                        floor=166 if battle else 204
                        cond=(113+179*hp//100000 if battle else 165+130*hp//100000)
                        raw=(b*(4096-614*load//cap)//4096)*max(floor,min(cond,256))//1024
                        if battle:
                            # The battle multiplier belongs AFTER wind and captain.
                            # The shared stat query only accounts for cargo.
                            if mode&4:
                                assert run('battleSpeed',{'s':s},0x6129ce)[0]==raw
                            else:
                                assert run('battleSpeed',{'s':s})[1]==load
                        elif not mode&12:
                            assert run('navigation',{'c':s})[2]==load
                            assert run('eta',{'c':s})[2]==load
                            assert run('segment',{'s':s})[1]==load
                        else:
                            expected=raw*(2 if mode&8 else 1)
                            actual=run('navigation',{'c':s},END,4)[0]
                            assert actual==run('eta',{'c':s},0x516a9f)[1]
                            assert actual==run('segment',{'s':s},0x516f1f)[0]
                            assert actual==expected,(mode,battle,b,hp,load,actual,expected)
                            if mode&8:
                                map_calls+=3
                                assert (read(STATUS+100),read(STATUS+104))==(raw,expected)
                        assert read(STATUS+96)==map_calls
                        tests+=1
    print('PASS: ownership, cash, 2 offices, 20 goods, 11 weapons, hull, boarding, convoy, shipyard, toggles, multiplayer.')
    print('PASS:',tests,'speed cases,',limit_cases,'battle limits,',acceleration_cases,'acceleration cases.')
def check_demolition():
    initialize()
    setmode(255)
    town,pool,view,xy,vt,manager,worldmap=0x850000,0x851000,0x852000,0x853000,0x854000,0x855000,0x860000
    put(W+0x68,town)
    put(town+0x75c,pool)
    put(town+0x776,5,2)
    put(town+0x784,2,2)
    put(O+2*1100+0x2c4,2,2)
    put(O+2*1100+0x2c6,0,1)
    put(O+2*1100+0x2ca,0,2)
    put(O+0x2ca,65535,2)
    put(xy,37);put(xy+4,52)
    put(0x6e51ac,worldmap)
    put(vt+0xcc,0x700000); put(vt+0x34,0x700020)
    # Record button registration and method calls. Each mock uses thiscall.
    for n,(addr,args) in enumerate([(0x4b4e30,1),(0x700000,1),(0x700020,1),
                                     (0x599040,2),(0x4facd0,4),(0x51f050,1)]):
        uc.mem_write(addr,b'\x89\x0d'+code(manager+4*n)+b'\x8b\x44\x24\x04\xa3'+
                     code(manager+32+4*n)+b'\xc2'+struct.pack('<H',4*args))
    uc.mem_write(0x4dafe0,b'\x8b\x44\x24\x10\x8b\x15'+code(manager+64)+bytes.fromhex('8910 c21000'))
    put(manager+64,0xffffffff)
    def setup(owner,kind,work,construction=False):
        for addr in (town+0x762,town+0x764,O+0x2ce,O+0x2d0):put(addr,65535,2)
        head=town+0x762 if construction else town+0x764 if owner==255 else O+(0x2ce if work else 0x2d0)
        put(head,2,2)
        uc.mem_write(pool+16,bytes([24,54,owner,kind,1,0,0,0]))
        uc.mem_write(pool+8,bytes([37,52,owner,kind,3,0,0,1]))
        uc.mem_write(pool+24,bytes([62,51,owner,kind,255,255,0,1]))
        put(view+(0x644 if work else 0x4b4),xy)
        put(view+(0x63f if work else 0x4ad),owner,1)
        put(view+(0x63e if work else 0x4ae),kind,1)
        btn=view+(0x27c if work else 0xac)
        put(btn,vt)
        uc.mem_write(manager,bytes(60))
        args={'s':view,'b':manager,'c':owner,'a':1}
        run('workOpen' if work else 'homeOpen',args,
            None if owner==1 else 0x5a1c5e if work else 0x5af389)
        if read(manager):
            assert read(manager)==manager and read(manager+32)==btn
            assert read(manager+4)==read(manager+8)==btn
            assert read(manager+36)==read(manager+40)==1
            return True
        return False
    def allowed(work,original=1):
        put(ST+(20 if work else 24),original)
        return run('workButton' if work else 'homeButton',{'s':view})[0]
    def yes(owner,ok=True,action=0x26):
        uc.mem_write(ST+4,struct.pack('<5I',action,0,owner,37,52))
        run('demolishYes',finish=None if ok else 0x5afe0f,stack=-4 if ok else 0)
        if ok:assert read(ST-4)==ST+4
        return read(ST+12)
    def execute(native=False):
        run('demolishCommand',{'c':ST+4},None if native else END,-36 if native else 4)
    cases=0
    for kind in range(4,30):
        work=kind<21
        for owner in (0,255):
            for construction in (False,True):
                assert setup(owner,kind,work,construction)
                assert allowed(work)==1 and allowed(work,0)==0
                assert yes(owner)==(0x18000|(kind<<8)|owner)
                execute(owner!=255)
                if owner==255:
                    assert read(pool+20,2)==3 and read(pool+12,2)==65535
                    assert [read(manager+j) for j in (12,16,20,44,48,52)]==[worldmap,town+0x7a4,town,37,37,1]
                else:
                    assert read(ST+12)==owner and read(pool+20,2)==1
                cases+=1
    assert read(STATUS+80)==read(STATUS+84)==52
    for kind in (0,1,2,3,30,31,47,255):
        for work in (True,False):
            assert not setup(255,kind,work)
            yes(255,False)
    assert not setup(1,21,False) and allowed(False)==1
    assert yes(1)==1
    execute(True)
    assert yes(255,action=0x28)==255
    assert setup(255,21,False)
    put(pool+10,1,1)
    yes(255,False)
    for case in ('new kind','new owner','stop','siege','auction','multiplayer','new index'):
        assert setup(255,21,False)
        yes(255)
        if case=='new kind':put(pool+11,30,1)
        if case=='new owner':put(pool+10,1,1)
        if case=='stop':setmode(127)
        if case=='siege':put(town+0x2c8,16,1)
        if case=='auction':put(manager+64,1)
        if case=='multiplayer':put(0x6df2f0,4)
        if case=='new index':put(ST+12,read(ST+12)+65536)
        execute()
        assert read(pool+20,2)==1 and read(manager+20)==0,case
        put(town+0x2c8,0,1);put(manager+64,0xffffffff);put(0x6df2f0,0x12)
        setmode(255)
    assert setup(0,9,True)
    setmode(127)
    assert allowed(True)==0
    yes(0,False)
    assert not setup(255,29,False)
    setmode(255)
    put(0x6df2f0,4)
    assert not setup(0,4,True)
    assert yes(0)==0
    execute(True)
    print('PASS:',cases,'building cases, native buttons, linked lists, owner and type changes, disabled, protected types, auction, siege, multiplayer.')

def check_economy(factor=10):
    from unicorn import UC_HOOK_CODE
    initialize()
    if factor!=10:set_values('3456789,75,25,175,345,'+str(factor)+',100,2')
    office,merchant,biz=O+1100,M+0x650,0x850000
    put(biz+7,1,1)
    put(W+20,3<<8)
    for mask in (0,128,256,512,1007,1023):
        setmode(mask)
        for o,m,multi in ((office,merchant,False),(O,M,False),
                          (office,merchant,True),(office,M,False)):
            put(0x6df2f0,4 if multi else 0x12)
            free=mask&512 and o==office and m==merchant and not multi
            regs=run('dailyRent',{'s':o,'i':m,'a':1999},0x500240 if free else None)
            assert regs[0]==1999 and regs[1]==(0 if free else 3998)
            regs=run('utilization',{'s':31,'c':17,'b':o,'i':biz})
            multiple=factor if mask&256 and o==office and not multi else 1
            assert regs[5]==31*multiple and regs[1]==17*multiple
        put(0x6df2f0,0x12)
    assert read(STATUS+92)==3
    # Test the compiled cost bridge with a stand-in two-input recipe.
    # Re-enter it for every batch, as in the native production dispatcher.
    site,sz,entry=sites['productionCost']
    uc.mem_write(site+sz,bytes.fromhex('c20800'))
    uc.mem_write(0x4d4400,bytes.fromhex('c20c00'))
    invoke=bytes.fromhex('6a00 6a00 68')+code(office)+b'\xb8'+code(entry)+b'\xff\xe0'
    uc.mem_write(0x4d3780,invoke)
    prices=[]
    def dispatch(cpu,addr,size,ctx):
        sp=cpu.reg_read(UC_X86_REG_ESP)
        assert cpu.reg_read(UC_X86_REG_ECX)==biz and read(sp+4)==office
        if addr==0x4d4400:
            prices.append((read(sp+8),read(sp+12)))
        elif read(office+20)>=2 and read(office+72)>=1:
            put(office+20,read(office+20)-2)
            put(office+72,read(office+72)-1)
            put(office+12,read(office+12)+10)
            put(office+44,read(office+44)+4)
    for a in (0x4d3780,0x4d4400):
        uc.hook_add(UC_HOOK_CODE,dispatch,begin=a,end=a)
    for mode,owner,kind,mp in ((0,1,5,0),(512,1,5,0),(256,0,5,0),(256,1,5,4),
                               (256,1,3,0),(256,1,5,0),(1007,1,5,0),(1023,1,5,0)):
        setmode(mode)
        put(office+0x2c4,owner,2);put(biz+6,kind,1);put(0x6df2f0,mp)
        for raw,other in [(200,100),(6,15),(15,1),(0,1)]:
            prices.clear()
            for off,val in ((12,10),(44,4),(20,raw),(72,other)):put(office+off,val)
            put(office+0x162,10,2);put(office+0x1e2,4,2)
            # The initial batch has already been posted to inventory.
            uc.mem_write(ST,code(office)+code(10)+code(4)+code(END))
            uc.reg_write(UC_X86_REG_ESP,ST)
            uc.reg_write(UC_X86_REG_ECX,biz)
            uc.emu_start(entry,END,count=25000)
            assert uc.reg_read(UC_X86_REG_EIP)==END
            assert uc.reg_read(UC_X86_REG_ESP)==ST+24
            n=min(factor-1,raw//2,other) if mode&256 and owner==1 and kind==5 and not mp else 0
            assert prices==[(10+10*n,4+4*n)],(mode,n,prices)
            assert (read(office+20),read(office+72))==(raw-2*n,other-n)
            assert (read(office+0x162,2),read(office+0x1e2,2))==prices[0]
        put(office+0x2c4,1,2);put(0x6df2f0,0x12)
    assert read(STATUS+88)==(12 if factor>1 else 0)
    print('PASS: x%d production, ingredient limits, byproducts, daily cost, history, utilization, player-only rent waiver.'%factor)

def check_values():
    global clock
    initialize()
    s,m,o,frame=S+384,M+0x650,O+1100,A+0x4000
    defaults=(5000000,100,100,50,200,10,100,200)
    cap=(999999999,1000,1000,1000,9999,100,1000,10000)
    def pack(v):return ','.join(map(str,v[:-1]))+',%d.%02d'%divmod(v[-1],100)
    cases=[(0,0,0,0,0,1,0,100),(12345678,175,0,200,317,3,150,150),(1,33,77,0,1,2,33,101),cap,
           (4321,0,1,1,999,17,1,9751),defaults]
    # Keep inherited switch bits and add only the features new to each release.
    for version in (16,17,18,19):
        for previous in (0,1,64,512,1007,1023,1024,2031,2047,4079,4095,129007,131071):
            if version<19 and previous>=4096:continue
            if version<18 and previous>=2048:continue
            if version==16 and previous>=1024:continue
            clock+=1000
            stub('GetTickCount',clock,0)
            addr=imports['GetPrivateProfileIntW']
            uc.mem_write(addr,bytes.fromhex('8b442408 80781031 7706 807812')+bytes([ord('4' if version==16 else str(version)[-1])])+
                         bytes.fromhex('7607 8b44240c c21000 b8')+code(previous)+bytes.fromhex('c21000'))
            uc.ctl_remove_cache(addr,addr+32)
            set_values('2345678,95,85,42,61,7'+(',212' if version>=17 else '')+(',1.5' if version>=18 else '')+(',735' if version==19 else ''),version)
            run('afterQueue')
            assert applied()==(2345678,95,85,42,61,7,212 if version>=17 else 100,150 if version>=18 else 200)
            assert read(STATUS+192)==(735 if version==19 else 1000)
            assert all(read(STATUS+232+4*i)==100 for i in range(5))
            assert read(STATUS+12)==previous|1966080|(126976 if version<19 else 0)|(2048 if version<18 else 0)|(1024 if version==16 else 0)
    # The migration tests included a goods lock. Start with empty warehouses again.
    initialize()
    put(frame-0x3c,A+4)
    setmode(1007)
    for v in cases:
        cash,nav,rise,limit,arms,batches,reload,sight=v
        set_values(pack(v))
        # Keep the last snapshot until a complete update (poll interval 350 ms).
        prev=applied();run('afterQueue');assert applied()==prev
        setmode(1007)
        assert applied()==v and not read(STATUS+152)
        assert read(m)==read(STATUS+24)==cash and read(M)==275
        assert read(STATUS+40)==arms and read(STATUS+36)==(arms+4)//5
        for j in (0,1,2,3):
            office=O+1100*j
            count=arms if j%2 else 0
            assert read(office+0x2bc)==count
            for i in range(20,24):assert read(office+4+4*i)==count*10
            for i in range(6):assert read(office+0x124+4*i)==count*read(0x672cb4+2*i,2)
        def scale(n,percent):return (n*(100+percent)+50)//100
        for typ,b in enumerate((635,693,520,578)):
            put(s+14,typ,1)
            speed=scale(b//4,nav)
            assert run('navigation',{'c':s},END,4)[0]==speed
            assert run('segment',{'s':s},0x516f1f)[0]==speed
            assert run('eta',{'c':s},0x516a9f)[1]==speed
        for idx in (1,0):
            put(A+4,idx)
            for goal in (0,1,3,72493,126888,190332,0x55555554):
                expected=scale(goal,limit) if idx else goal
                if expected>0x7fffffff:expected=goal
                assert run('battleLimit',{'p':frame,'a':goal})[0]==expected
            for gap in (6040,200000):
                assert run('riseNormal',{'a':A+4,'c':10,'d':gap})[1]==10+min(gap,scale(377,rise if idx else 0))
                assert run('riseFast',{'d':A+4,'a':10,'c':gap})[0]==10+min(gap,scale(6032,rise if idx else 0))
        put(A+4,1)
        put(m,67);put(o+0x2bc,73);setmode(0)
        assert (read(m),read(o+0x2bc))==(67,73) and applied()==v
        assert run('battleLimit',{'p':frame,'a':139})[0]==139
        assert run('riseNormal',{'a':A+4,'c':17,'d':999})[1]==394
        put(0x6df2f0,0x16);setmode(1007)
        assert (read(m),read(o+0x2bc))==(67,73) and read(STATUS+8)==0
        put(0x6df2f0,0x12)
    bad=['1,2,3,4,5,6','1,2,3,4,5,6,','1,,2,3,4,5,6','1,2,%3,4,5,6,7','0,0,0,0,1,0,1',
         '10,20,30,40,50,-1,99','1,2,3,4,5,1.2,0','1,2,3,4,5,6,'+'9'*96,
         '1,2,3,4,5,6,-1','1,2,3,4,5,6,0.5','1,2,3,4,5,6,50']
    bad+=['1,2,3,4,5,6,50,'+s for s in ('','0','0.99','1.','-2','+3','2.000','1..','2..5','x','3,5','101','100.01','999999999','1.2e8')]
    bad+=['1,2,3,4,5,0,50,2','1,2,3,4,5,6,0.5,2']
    for i,n in enumerate(cap):
        v=list(defaults);v[i]=n+1;bad.append(pack(v))
    for text in bad:
        set_values(text);setmode(4079,4079&~(1|8|64|32|256|1024|2048))
        assert (read(m),read(o+0x2bc))==(67,73) and read(STATUS+152)==1 and applied()==defaults
    set_values(pack(cases[1]));setmode(1007)
    assert applied()==cases[1] and not read(STATUS+152)
    set_values('');setmode(1007)
    assert applied()==defaults and read(m)==5000000 and read(o+0x2bc)==200
    print('PASS: legacy fields, live update, bounds, bad snapshots, recovery and 1.6 through 1.9 migration.')

def check_reload():
    initialize()
    frame=A+0x4000
    fight=A+0x500
    paths=[('reloadA',0x88),('reloadB',0x94)]
    def config(percent,mask=1024):
        set_values('2345678,25,50,75,45,3,'+str(percent)+',2')
        setmode(mask)
        assert applied()[6]==percent
    def tick(path,b,step):
        label,slot=path
        put(frame-slot,b)
        put(fight+0xac8,step==16,1)
        before=bytes(uc.mem_read(b,0x168)) if b else None
        regs=run(label,{'a':13,'c':17,'d':23,'b':31,'p':frame,'s':41,'i':53})
        assert regs==(13,b,23,31,frame,41,53)
        if not b:return
        after=bytes(uc.mem_read(b,0x168))
        assert before[:0x130]==after[:0x130] and before[0x132:]==after[0x132:]
        # Native logic immediately following the bridge consumes 1 or 16 units.
        for side in (0,1):
            loc=b+0x130+side
            put(loc,max(0,read(loc,1)-step),1)
        return tuple(uc.mem_read(b+0x130,2))
    cases=0
    for path in paths:
        for percent in (0,1,10,25,33,50,75,99,100,125,150,200,251,999,1000):
            config(percent)
            for step in (1,16):
                for side in (0,1):
                    put(A+0x130,150<<(8*side),2)
                    starts,ends=read(STATUS+156),read(STATUS+160)
                    speed=step*(100+percent)
                    duration=(15000+speed-1)//speed
                    for i in range(1,duration+1):
                        out=tick(path,A,step)
                        assert out[side]==max(0,150-i*speed//100) and out[1-side]==0
                        assert read(STATUS+160)==ends+(i==duration)
                    assert read(STATUS+156)==starts+1
                    assert read(STATUS+164)==duration and read(STATUS+168)==side
                    assert tick(path,A,step)==(0,0)
                    cases+=1
        for mask in (0,64,1023,1024,2047):
            config(100,mask)
            for mp in (0,4,8,12):
                put(0x6df2f0,0x12|mp)
                for idx in (0,1,2,3,4,65535,0xffffffff):
                    put(A+4,idx)
                    for step in (1,16):
                        put(A+0x130,150+256*17,2)
                        delta=step*(2 if mask&1024 and not mp and idx in (1,3) else 1)
                        assert tick(path,A,step)==(150-delta,max(0,17-delta))
                        cases+=1
                put(0x6df2f0,0x12)
                put(A+4,1)
        tick(path,0,1)
        # Concurrent reloads on two ships, one gun deck fires a tick later.
        b=A+0x200
        put(b+4,3);put(b+0x12c,fight)
        config(50)
        put(A+0x130,150,2);put(b+0x130,150*256,2)
        assert tick(path,A,1)==(149,0)
        put(A+0x131,150,1)
        assert tick(path,b,1)==(0,149)
        assert tick(path,A,1)==(147,149)
        assert tick(path,b,1)==(0,147)
        config(200)
        assert tick(path,A,1)==(144,146)
        config(200,64)
        assert tick(path,A,1)==(143,145)
        config(100)
        assert tick(path,A,16)==(111,113)
        put(S+384,2,1)
        assert tick(path,A,1)==(110,112)
        put(S+384,1,1)
        assert tick(path,A,1)==(108,110)
    print('PASS:',cases,'reload cases, both paths, independent broadsides, two ships, mid-reload changes and ownership.')

def check_sight():
    initialize()
    owner=S+384
    tests=0
    for value,factor in [('1',100),('1.01',101),('1.25',125),('1.5',150),('2.00',200),('3',300),
                         ('7.83',783),('11',1100),('45.67',4567),('99.99',9999),('100',10000)]:
        set_values('2000000,200,100,50,100,10,200,'+value)
        for mode in (0,8,2047,2048,4079,4095):
            setmode(mode)
            assert applied()[7]==factor and not read(STATUS+152)
            for mp in (0,4,8,12):
                put(0x6df2f0,0x12|mp)
                for ship in (S,owner,owner+1,S+2*384,S+3*384,S+4*384,0):
                    ours=not mp and ship in (owner,S+3*384)
                    scale=factor if ours and mode&2048 else 100
                    for width in (60,100,140):
                        old=(width+10)**2
                        radius=(width*scale+50)//100
                        limit=old*scale*scale//10000
                        put(F+0xfa,width*width,2)
                        put(F+0xfc,old,2)
                        put(F+0xfe,width,2)
                        before=bytes(uc.mem_read(F,0x100))
                        def call(name,d2):
                            args={'a':0,'d':0,'i':F,'s':ship,'b':72,'c':39,'p':d2}
                            flags=0x247
                            uc.reg_write(UC_X86_REG_EFLAGS,flags)
                            out=run(name,args)
                            assert uc.reg_read(UC_X86_REG_EFLAGS)&0x8d5==flags&0x8d5
                            return out
                        scans=read(STATUS+172)
                        assert call('sightWest',12)==(radius,39,0,72,12,ship,F)
                        assert call('sightEast',12)==(0,39,radius,72,12,ship,F)
                        assert read(STATUS+172)==scans+ours
                        if ours:assert (read(STATUS+176),read(STATUS+180))==(width,radius)
                        for d2 in (old,old+1,limit,limit+1):
                            held=read(STATUS+184)
                            assert call('sightExisting',d2)==(limit,39,0,72,d2,ship,F)
                            assert read(STATUS+184)==held+(old<d2<=limit)
                            if old<d2<=limit:assert read(STATUS+188)==d2
                        assert bytes(uc.mem_read(F,0x100))==before
                        tests+=1
            put(0x6df2f0,0x12)
    # Live ownership and local-player changes; don't retain a previous bonus.
    put(owner,0,1)
    assert run('sightWest',{'i':F,'s':owner})[0]==140
    put(owner,1,1)
    assert run('sightWest',{'i':F,'s':owner})[0]==14000
    put(0x6dfc14,0xff)
    assert run('sightExisting',{'i':F,'s':owner})[0]==22500
    print('PASS:',tests,'map sight cases, both directions, retention, fractions, ownership, switches and multiplayer.')

def check_v19():
    initialize()
    office=O+1100
    own=M+0x650
    view,pool,hdr=0x850000,0x852000,0x854000
    prefix='2000000,100,100,100,100,10,500,1.25,'
    # New decimal in the middle, new multiplier at the end.
    for invalid in ('0','3001','1.0','1,0','-1','','2 ','0x04','999999999'):
        set_values(prefix+invalid,19)
        setmode(8192,0)
        assert read(STATUS+152)==1
    set_values(prefix+'1000',19)
    setmode(8192)
    assert applied()[7]==125 and read(STATUS+192)==1000 and read(STATUS+72)==500000
    put(view+0xf8,1);put(view+0x1b8,pool);put(pool+3,30,1)
    put(0x6734e5,200,1)
    total=0
    for factor in (1,2,10,999,1000,3000):
        set_values(prefix+str(factor),19)
        for raw in (0,50,250,450,1050,1250,2050,65535):
            for mode,owner,net in ((8192,1,0),(0,1,0),(8192,0,0),(8192,1,4)):
                o=O+owner*1100
                put(o+0x2ec,raw,2);put(o+0x2ee,200,2);put(pool+2,owner,1)
                put(0x6df2f0,18|net)
                setmode(mode)
                eff=factor if mode and owner and not net else 1
                value=min(raw*eff,0x7fffffff//2000)
                if not net and owner:assert read(STATUS+72)==raw*10*eff
                assert run('officeTotal',{'i':o})[0]==raw*eff
                assert run('officePlanned',{'i':o})[0]==200*eff
                for key in ('warehouseInfo','warehouseFuture'):
                    assert run(key,{'s':view})[1]==200*eff
                for k,reg,idx in (('officeRisk','s',0),('officeRatio','s',1),('officeRent','s',1),
                                  ('officeTradeC','p',0),('officeTradeD','p',0)):
                    assert run(k,{reg:o})[idx]==value
                for letter in 'EFGH':
                    assert run('officeTrade'+letter,{'a':o})[1]==value
                for letter,eq,ne in [('A',0x4a858c,0x4a85a2),('B',0x4a8831,0x4a8843)]:
                    put(view+0x738,0x1234567)
                    run('officeTrade'+letter,{'a':o,'s':view},ne)
                    assert read(view+0x738)==value*2000
                    run('officeTrade'+letter,{'a':o,'s':view},eq)
                for letter,sp in zip('ABC',(12,4,8)):
                    run('officeShow'+letter,{'s':view,'d':value*10},stack=-sp)
                    assert read(ST-4)==raw*eff*10
                assert read(o+0x2ec,2)==raw and read(o+0x2ee,2)==200
                total+=1
    print('PASS:',total,'storage configurations, live changes, all trading displays, rent and 16-bit isolation.')
    put(0x6df2f0,18)
    setmode(0)
    for net in (0,4):
        put(0x6df2f0,18|net)
        for mask in (0,16384):
            setmode(mask)
            for merchant in (M,own):
                before=bytes(uc.mem_read(merchant,0x650))
                boost=merchant==own and mask and not net
                assert run('repWorld',{'c':merchant},END if boost else None,4 if boost else -4)[0]==(32767 if boost else 0)
                assert run('repCandidate',{'s':merchant,'a':70})[0]==(32767 if boost else 70)
                for town in range(24):
                    if boost:
                        assert run('repLocal',{'c':merchant,'d':town},END,8)[0]==32767
                    else:
                        run('repLocal',{'c':merchant,'d':town})
                        uc.reg_write(UC_X86_REG_FPTAG,0xffff)
                    for key in ('repRankA','repRankB','repRankC','repRankD','repRankE','repPost','repPrice'):
                        addr,n,_=sites[key]
                        dst=addr+n
                        uc.mem_write(dst,b'\xd9\x1d'+code(view)+b'\x90')
                        run(key,{'c':merchant,'a':town,'s':merchant,'b':town},dst+6)
                        assert read(view)==(0x46fffe00 if boost else read(merchant+0x2fc+4*town))
                assert before==bytes(uc.mem_read(merchant,0x650))
    print('PASS: local and world reputation, ranks, unchanged saved merchant fields.')
    put(0x6df2f0,18)
    task,order=0x856000,0x857000
    cases=0
    for kind,cast,left,n in ((0x2e,16,14,2),(0x21,18,16,2),(0x20,12,16,4)):
        for pick in range(n):
            for owner,mode,net in ((1,65536,0),(0,65536,0),(1,0,0),(1,65536,4)):
                put(0x6df2f0,18|net);setmode(mode)
                ok=owner and mode and not net
                uc.mem_write(task,bytes(24));put(task+6,kind,2)
                put(order+4,owner);put(order+8,pick);put(order+12,pick)
                if kind==0x2e:put(task+12,pick,1)
                for j in range(n):
                    put(task+cast+j,j+3,1);put(task+left+j,6-j,1)
                if kind==0x20:
                    put(ST+8,order)
                    run('leaderVote',{'c':task+left+pick,'d':pick,'a':1},stack=16)
                elif kind==0x21:run('hanseVote',{'a':task,'s':order,'d':1})
                else:run('townVote',{'p':task,'s':order})
                for j in range(n):
                    value=read(task+cast+j,1)+read(task+left+j,1)
                    assert value==(((9*n+(kind!=0x2e)) if j==pick else 0) if ok else 9+(kind!=0x2e and j==pick))
                cases+=1
    put(0x6df2f0,18);setmode(65536)
    put(task+6,0x2e,2);put(task+12,0,1);put(order+4,1);put(order+8,0);put(order+12,2)
    prior=bytes(uc.mem_read(task,24))
    run('townVote',{'p':task,'s':order})
    assert bytes(uc.mem_read(task,24))==prior
    print('PASS:',cases,'town, league and candidate ballots, plus abstention.')
    initialize()
    # Model the original one-unit completion method. It unlinks just the head.
    town=hdr+0x9f8
    put(W+0x68,hdr);put(town+0x2c0,1,1);put(town+0x75c,pool);put(town+0x776,6,2)
    put(town+0x762,0,2)
    uc.mem_write(0x51ff30,bytes.fromhex('0fb78162070000 8b915c070000 8d04c2 668b5004 66899162070000 c6400600 66c74004ffff c20400'))
    for i,(owner,kind) in enumerate([(0,4),(1,22),(1,30),(255,25),(1,12),(1,47)]):
        uc.mem_write(pool+i*8,bytes([17,i,owner,kind,i+1,0,15,0]))
    put(office+0x2ec,0,2);put(office+0x2ee,250,2);put(office+0x2f0,4,2)
    setmode(0)
    put(0x6df2f0,22);setmode(4096)
    assert read(office+0x2f0,2)==4 and read(pool+12,2)==2
    put(0x6df2f0,18);setmode(4096|8192)
    assert read(office+0x2f0,2)==0 and read(office+0x2ec,2)==50 and read(office+0x2ee,2)==200
    assert [read(pool+8*i+6,1) for i in range(6)]==[15,0,0,15,0,15]
    assert (read(town+0x762,2),read(pool+4,2),read(pool+28,2))==(0,3,5)
    run('afterQueue')
    assert read(STATUS+212)==3 and read(STATUS+216)==1 and read(STATUS+72)==500000
    print('PASS: instant office, housing, warehouse and business. No repeated work or foreign completion.')
    initialize()
    ship=S+384
    put(S+384*3+0x134,5,2)
    setmode(32768)
    assert read(ship+0x40,2)==20 and read(S+0x40,2)==0 and read(S+384*3+0x40,2)==0
    assert read(STATUS+200)==20==read(STATUS+204) and read(STATUS+208)==1
    put(ship+0x40,7,2);run('afterCommand');assert read(ship+0x40,2)==20
    setmode(0);put(ship+0x40,12,2);run('afterQueue');assert read(ship+0x40,2)==12
    put(0x6df2f0,22);setmode(32768);assert read(ship+0x40,2)==12
    print('PASS: crew replenishment, shipyard, ownership and stop.')

def check_v20():
    initialize()
    mood,guard,sea,land=131072,262144,524288,1048576
    allnew=mood|guard|sea|land
    towns,pool,siege,seaFight=0x730000,0x7a0000,0x7b0000,0x7c0000
    put(W+16,40);put(W+0x68,towns)
    for i in range(40):
        town=towns+0x9f8*i
        put(town+0x2c0,i,1);put(town+0x6f1,1 if i%3==0 else 2,1)
        put(town+0x75c,pool);put(town+0x768,0,2);put(town+0x776,7,2)
    # Gate at (12,20). Tower distances squared are 72, 100 and 468.
    # Also include a disabled tower, a harbor gun and an unrelated building.
    for i,(x,y,t,off) in enumerate([(12,20,0x34,0),(9,12,0x32,0),(7,18,0x33,0),
                 (6,0,0x32,0),(8,9,0x32,1),(7,18,0x31,0),(7,18,10,0)]):
        uc.mem_write(pool+i*8,bytes([x,y,255,t,i+1,0,off,0]))
    prefix='2000000,100,100,100,100,10,500,1,1000,'
    for bad in ('1,2,3,4','0,1,2,3,4,5','1,1,1,,1','-1,0,0,0,0','0,0,0,0,1001','1,0,3.5,1,2'):
        set_values(prefix+bad,20);setmode(allnew,mood)
        assert read(STATUS+152)==1
    set_values(prefix+'50,100,25,50,300',20)
    setmode(allnew)
    assert read(STATUS+152)==0 and read(STATUS+252)==14
    assert [read(STATUS+232+4*i) for i in range(5)]==[50,100,25,50,300]
    assert read(STATUS+256)==0x700
    for i in range(4):assert read(S+i*384+0x3e,2)==(0x700 if i&1 else 0)
    for label in ('moraleSolo','moraleConvoy'):
        for mode,idx,net,hp in [(mood,1,0,10),(mood,0,0,10),(mood,1,4,10),(0,1,0,10),(mood,1,0,0)]:
            put(0x6df2f0,18|net);setmode(mode)
            s=S+idx*384
            put(s+0x18,hp);put(s+0x3e,0x100,2);put(s+0x40,37,2)
            a=run(label,{'a':0x12345678,'s':s})[0]
            expected=0x700 if mode and idx and not net and hp else 0xff
            assert read(s+0x3e,2)==expected and a==0x12345600+(expected&255)
            assert read(s+0x40,2)==37
            put(s+0x18,10)
    print('PASS: 2.0 values, invalid inputs, recovery, solo and convoy morale independent of crew.')
    def scale(n,p):return (n*(100+p)+50)//100
    tests=0
    for args in [(0,0,0,0,0),(50,100,25,50,300),(1,1,1,1,1),(1000,)*5]:
        set_values(prefix+','.join(map(str,args)),20)
        for mode,net in [(allnew,0),(guard,0),(sea,0),(land,0),(0,0),(allnew,4),(allnew,8)]:
            put(0x6df2f0,18|net);setmode(mode)
            for idx in [*range(40),40,255]:
                on=mode if not net and idx<40 and idx%3==0 else 0
                troops,sr,sh,lr,lh=[v if on&bit else 0 for bit,v in zip((guard,sea,sea,land,land),args)]
                put(seaFight+0x1e98,idx,1);put(siege+0x5d3,idx,1)
                regs={'p':seaFight,'s':siege}
                uc.reg_write(UC_X86_REG_EFLAGS,0x42)
                run('coastSearch',regs)
                assert read(ST+0x28)==720**2*(100+sr)**2//10000
                assert uc.reg_read(UC_X86_REG_EFLAGS)&64
                assert run('coastDistance',dict(regs,a=720))[0]==72000//(100+sr)
                put(ST+0x5c,1002);run('coastShot',regs)
                assert read(ST+0x5c)==scale(1002,sh)
                for k,(ram,total,off,hit) in enumerate([(0,0,0x44,82),(0,18,0x1c,116),(1,18,0x54,23)]):
                    put(siege+0x22e,ram,2);put(ST+0x14,total,2);put(ST+0x20,1,1)
                    for n in (0x44,0x1c,0x54):put(ST+n,101)
                    assert run('landVolley',regs)[0]==1
                    guns=1+(72*(100+lr)**2>=1000000)+(72*(100+lr)**2>=4680000)
                    for n in (0x44,0x1c,0x54):
                        assert read(ST+n)==scale(101,troops)+(scale(guns*hit,lh)-hit if n==off else 0)
                assert run('landPursuit',dict(regs,a=21))[0]==scale(42,troops)
                put(siege+4,900)
                run('armedGate',regs,0x629291)
                assert read(siege+4)==900-scale(27,lh)
                put(siege+4,12)
                assert run('armedGate',regs,0x629286)[0]==12
                limit=840**2*(100+lr)**2//10000
                for label in ('landEngine','landRanged','landFallback','landFront'):
                    for delta in (0,1):
                        run(label,{'b':siege,'i':limit+delta})
                        assert bool(uc.reg_read(UC_X86_REG_EFLAGS)&64)==(delta==0)
                tests+=1
    put(0x6df2f0,18);setmode(allnew);put(seaFight+0x1e98,0,1)
    put(siege+0x5d3,0,1);put(siege+0x22e,0,2);put(ST+0x14,75,2)
    put(ST+0x1c,-995);put(ST+0x20,1,1);run('landVolley',{'s':siege})
    assert read(ST+0x1c)==(1<<32)-995  # Native hit + 116 must not wrap from the bonus.
    for off,value in ((0x6f1,2),(0x2c0,1),(0x6f1,255)):
        put(towns+off,value,1);run('coastSearch',{'p':seaFight})
        assert read(ST+0x28)==720**2
        put(towns+off,int(off==0x6f1),1);run('coastSearch',{'p':seaFight})
        assert read(ST+0x28)==(720*11)**2
    # Mock the visual routine. The supplemental pass must be isolated.
    uc.mem_write(0x62e970,bytes.fromhex('0fb78142020000 a3')+code(0x7d0000)+bytes.fromhex('c3'))
    put(siege+0x5d3,0,1);put(siege+0x77,1,1);put(siege+0x242,1,2)
    before=bytes(uc.mem_read(siege,0x650))
    run('landView',{'c':siege,'s':siege})
    assert read(0x7d0000)==2 and bytes(uc.mem_read(siege,0x650))==before
    put(towns+0x6f1,0,1);run('landView',{'c':siege,'s':siege})
    assert read(0x7d0000)==1
    print('PASS:',tests,'defense cases, 40 towns, mayor changes, all targets, independent bonuses and multiplayer.')

if __name__=='__main__':
    if not __debug__:raise RuntimeError('Please run without -O')
    initialize()
    check()
    check_demolition()
    check_values()
    check_reload()
    check_sight()
    check_v19()
    check_v20()
    for multiplier in (1,3,10,100):check_economy(multiplier)
