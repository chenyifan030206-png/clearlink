"""Local-only mutual TLS test. Synthetic video, no desktop or OS input."""
import ctypes as c
import time, struct
import hashlib, socket, ssl, subprocess, tempfile, sys, secrets
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

lib=c.CDLL(sys.argv[1])
P,G,U=c.c_void_p,c.c_uint64,c.c_uint
lib.cl_create.restype=P
for name,args in dict(create=[G],destroy=[P],bind=[P,G,U,U],consent=[P,G,U,U,U,U],
                      dispatch=[P,G,U,G],revoke=[P]).items():
    getattr(lib,'cl_'+name).argtypes=args
lib.cl_destroy.restype=lib.cl_revoke.restype=None

def exact(conn,n):
    out=bytearray()
    while len(out)<n:
        data=conn.recv(n-len(out))
        if not data: raise EOFError()
        out.extend(data)
    return bytes(out)

def ff(args,data=None):
    return subprocess.run(['ffmpeg','-v','error',*args],input=data,check=True,
                          timeout=15,stdout=subprocess.PIPE).stdout

video=ff(['-f','lavfi','-i','testsrc2=size=640x360:rate=30','-frames:v','30',
          '-c:v','libx264','-preset','ultrafast','-tune','zerolatency','-bf','0','-f','h264','-'])
def cert(name):
    crt,key=root/(name+'.pem'),root/(name+'.key')
    subprocess.run(['openssl','req','-x509','-newkey','ec','-pkeyopt','ec_paramgen_curve:P-256',
                    '-nodes','-days','1','-subj','/CN='+name,'-keyout',key,'-out',crt],
                   stderr=subprocess.PIPE,check=True)
    return crt,key
def ctx(server,identity,trust):
    obj=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER if server else ssl.PROTOCOL_TLS_CLIENT)
    obj.minimum_version=ssl.TLSVersion.TLSv1_3
    obj.load_cert_chain(*identity)
    obj.load_verify_locations(cafile=trust[0])
    obj.verify_mode=ssl.CERT_REQUIRED
    return obj

def run(case):
    with socket.socket() as listener, ThreadPoolExecutor(1) as pool:
        listener.bind(('127.0.0.1',0)); listener.listen(1); listener.settimeout(5)
        epoch=secrets.randbits(63) or 1
        def host():
            raw,_=listener.accept()
            raw.settimeout(5)
            session=lib.cl_create(epoch)
            try:
                with server.wrap_socket(raw,server_side=True) as conn:
                    # The TLS record layer authenticates this single-use challenge.
                    # Both endpoints are pinned fixtures. No DTLS claim.
                    challenge=struct.pack("!BBQ32s",1,2,epoch,secrets.token_bytes(32))
                    deadline=time.monotonic()+2
                    conn.sendall(challenge)
                    response=exact(conn,len(challenge))
                    if response!=challenge or time.monotonic()>=deadline:
                        conn.sendall(bytes(4))
                        return conn.version()
                    assert lib.cl_bind(session,epoch,1,1)
                    assert not lib.cl_dispatch(session,epoch,1,1)
                    mask=lib.cl_consent(session,epoch,1,31,0 if case=='deny' else 31,31)
                    assert not lib.cl_dispatch(session,epoch,2,1)
                    if case=='revoke': lib.cl_revoke(session)
                    if mask and lib.cl_dispatch(session,epoch,1,2):
                        conn.sendall(len(video).to_bytes(4,'big')+video)
                    else: conn.sendall(bytes(4))
                    return conn.version()
            finally: lib.cl_destroy(session)
        result=pool.submit(host)
        with socket.create_connection(listener.getsockname(),timeout=5) as raw:
            with (unknown if case=='unknown' else client).wrap_socket(raw,server_hostname='host') as conn:
                try:
                    response=exact(conn,42)
                    if case=='wrong-role': response=response[:1]+bytes([1])+response[2:]
                    if case=='replay': response=previous[0]
                    if case=='expired': time.sleep(2.1)
                    if case=='deny': previous.append(response)
                    conn.sendall(response)
                    size=int.from_bytes(exact(conn,4),'big')
                except (ssl.SSLError,EOFError,ConnectionResetError):
                    assert case=='unknown'
                    assert isinstance(result.exception(),ssl.SSLCertVerificationError)
                    print('PASS untrusted client rejected by TLS')
                    return
                assert case!='unknown' and size<=2**21
                data=exact(conn,size)
        version=result.result()
        if case=='view':
            assert data==video
            frames=ff(['-f','h264','-i','-','-pix_fmt','yuv420p','-f','rawvideo','-'],data)
            assert len(frames)==640*360*3//2*30
            print('PASS',version,'640x360 H.264 30 decoded frames, bytes',size,'sha256',hashlib.sha256(data).hexdigest())
        else:
            assert not size
            print('PASS',case,'zero video bytes')
if not __debug__: raise RuntimeError('run without -O')
with tempfile.TemporaryDirectory() as t:
    root=Path(t)
    a,b,d=cert('host'),cert('client'),cert('unknown')
    server,client,unknown=ctx(True,a,b),ctx(False,b,a),ctx(False,d,a)
    previous=[]
    for case in ('unknown','deny','wrong-role','replay','expired','revoke','view'): run(case)
