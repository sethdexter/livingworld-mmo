import socket,struct,threading,re,http.server
import sys; me=sys.argv[1]
class H(http.server.BaseHTTPRequestHandler):
    def log_message(s,*a): pass
    def out(s,t,c=200):
        b=t.encode(); s.send_response(c); s.send_header("Content-Length",str(len(b))); s.end_headers(); s.wfile.write(b)
    def do_GET(s): s.out('<root xmlns="urn:schemas-upnp-org:device-1-0"><device><serviceList><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>/c</controlURL></service></serviceList></device></root>')
    def do_POST(s):
        b=s.rfile.read(int(s.headers["Content-Length"])).decode(); w=s.headers["SOAPAction"].split("#")[1].strip('"'); print(w,re.findall(r"<(New\w+)>([^<]*)",b),flush=True)
        if w=="GetSpecificPortMappingEntry": return s.out("<a><errorCode>714</errorCode></a>",500)
        s.out("<a><NewExternalIPAddress>203.0.113.7</NewExternalIPAddress></a>")
h=http.server.ThreadingHTTPServer((me,0),H); threading.Thread(target=h.serve_forever,daemon=True).start()
u=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); u.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1); u.bind(("",1900)); u.setsockopt(socket.IPPROTO_IP,socket.IP_ADD_MEMBERSHIP,socket.inet_aton("239.255.255.250")+socket.inet_aton(me)); print("router at",me,flush=True)
while True:
    d,a=u.recvfrom(2000)
    r=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); r.bind((me,0)); r.sendto(f"HTTP/1.1 200 OK\r\nLOCATION: http://{me}:{h.server_port}/r.xml\r\n\r\n".encode(),a)
