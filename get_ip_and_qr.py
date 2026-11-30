import socket
import subprocess
import re
import os
import qrcode

VIRTUAL_HINTS = ("vethernet", "wsl", "virtualbox", "vmware", "hyper-v", "bluetooth", "loopback", "tunnel", "teredo", "isatap")

def is_virtual(adapter_name: str) -> bool:
    low = adapter_name.lower()
    return any(h in low for h in VIRTUAL_HINTS)

def get_lan_ips():
    ips = []
    try:
        output = subprocess.check_output("ipconfig", text=True, errors="ignore")
        current_adapter = "Unknown"
        for line in output.splitlines():
            if "adapter" in line:
                current_adapter = line.strip().rstrip(":")
            elif "IPv4 Address" in line or "IPv4-Adresse" in line:
                m = re.search(r"(\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})", line)
                if m:
                    ip = m.group(1)
                    if not ip.startswith("127.") and not ip.startswith("169.254.") and not is_virtual(current_adapter):
                        ips.append((current_adapter, ip))
    except Exception:
        pass

    if not ips:
        try:
            s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
            s.connect(("8.8.8.8", 80))
            ip = s.getsockname()[0]
            s.close()
            if not ip.startswith("127.") and not ip.startswith("169.254."):
                ips.append(("Active Connection", ip))
        except Exception:
            pass

    if not ips:
        ips.append(("Localhost", "127.0.0.1"))
    return ips

def score_ip(item):
    adapter, ip = item
    low = adapter.lower()
    if ip == "192.168.137.1":
        return 0  # Windows Laptop Mobile Hotspot (highest priority when active)
    if ip.startswith("192.168.137."):
        return 1
    if "local area connection*" in low or "wi-fi direct" in low:
        return 2
    if any(w in low for w in ["wifi", "wi-fi", "wireless", "wlan"]):
        return 3
    if ip.startswith("172.20.") or ip.startswith("192.168.43."):
        return 4  # iPhone / Android USB or Phone Hotspot
    if ip.startswith("192.168.") or ip.startswith("10.") or ip.startswith("172."):
        return 5
    return 6

def describe_mode(adapter, ip):
    if ip == "192.168.137.1" or ip.startswith("192.168.137."):
        return "Laptop Windows Mobile Hotspot"
    if ip.startswith("172.20.") or ip.startswith("192.168.43."):
        return "Mobile Phone Hotspot / Wi-Fi"
    if any(w in adapter.lower() for w in ["wifi", "wi-fi", "wireless", "wlan"]):
        return "Wi-Fi / Mobile Hotspot"
    return adapter

def make_qr(url, out_path):
    qr = qrcode.QRCode(
        version=1,
        error_correction=qrcode.constants.ERROR_CORRECT_M,
        box_size=10,
        border=4,
    )
    qr.add_data(url)
    qr.make(fit=True)
    img = qr.make_image(fill_color="black", back_color="white")
    img.save(out_path)
    return qr

def main():
    ips = sorted(get_lan_ips(), key=score_ip)
    # Deduplicate by IP while keeping priority order
    seen = set()
    unique_ips = []
    for item in ips:
        if item[1] not in seen:
            seen.add(item[1])
            unique_ips.append(item)

    adapter, best_ip = unique_ips[0]
    port = 5000
    target_url = f"http://{best_ip}:{port}"
    login_url = f"{target_url}/Account/Login"
    mode_label = describe_mode(adapter, best_ip)

    print("=" * 64)
    print("      COLLEGE MANAGEMENT SYSTEM - CLASSROOM DEMO")
    print("      Government Degree College Madyan, Swat")
    print("=" * 64)
    print(f" Active Mode      : {mode_label}")
    print(f" Detected Adapter : {adapter}")
    print(f" Laptop Local IP  : {best_ip}")
    if len(unique_ips) > 1:
        for alt_a, alt_ip in unique_ips[1:]:
            print(f" Alternate Link   : http://{alt_ip}:{port} ({describe_mode(alt_a, alt_ip)})")
    print()
    print(" >>> CLASSROOM DEMO URL (Give this to students/teachers): <<<")
    print(" ┌──────────────────────────────────────────────────────────┐")
    print(f" │  {target_url.center(56)}  │")
    print(" └──────────────────────────────────────────────────────────┘")
    print()

    script_dir = os.path.dirname(os.path.abspath(__file__))
    wwwroot = os.path.join(script_dir, "wwwroot")
    qr_img_path = os.path.join(wwwroot, "demo_qr.png")
    qr = make_qr(target_url, qr_img_path)

    alt_html = ""
    alt_qr_path = os.path.join(wwwroot, "demo_qr_alt.png")
    if len(unique_ips) > 1:
        alt_a, alt_ip = unique_ips[1]
        alt_url = f"http://{alt_ip}:{port}"
        make_qr(alt_url, alt_qr_path)
        alt_html = f"""
        <div class="alt-box">
            <div class="alt-title">Alternate Network / Adapter ({describe_mode(alt_a, alt_ip)})</div>
            <div class="alt-flex">
                <img src="/demo_qr_alt.png" alt="Alternate QR Code">
                <div>
                    <div>URL: <a href="{alt_url}" target="_blank">{alt_url}</a></div>
                    <div style="margin-top:4px;">Login: <a href="{alt_url}/Account/Login" target="_blank">{alt_url}/Account/Login</a></div>
                </div>
            </div>
        </div>
        """
    elif os.path.exists(alt_qr_path):
        try:
            os.remove(alt_qr_path)
        except Exception:
            pass

    print(" Scan this QR Code with any phone camera on the Hotspot / Wi-Fi:")
    print()
    qr.print_ascii(invert=True)
    print()

    html_content = f"""<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>CollegeMS Classroom Demo - Connect Mobile</title>
    <style>
        * {{ margin: 0; padding: 0; box-sizing: border-box; }}
        body {{
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
            background: linear-gradient(135deg, #0d1b2a 0%, #1b263b 100%);
            color: #ffffff;
            min-height: 100vh;
            display: flex;
            align-items: center;
            justify-content: center;
            padding: 24px;
        }}
        .card {{
            background: rgba(255, 255, 255, 0.07);
            backdrop-filter: blur(16px);
            border: 1px solid rgba(255, 255, 255, 0.15);
            border-radius: 24px;
            max-width: 840px;
            width: 100%;
            padding: 36px 40px;
            box-shadow: 0 25px 50px -12px rgba(0, 0, 0, 0.5);
            text-align: center;
        }}
        .badge {{
            display: inline-block;
            background: #2563eb;
            color: white;
            font-size: 13px;
            font-weight: 600;
            padding: 6px 16px;
            border-radius: 9999px;
            text-transform: uppercase;
            letter-spacing: 0.05em;
            margin-bottom: 12px;
        }}
        h1 {{
            font-size: 28px;
            font-weight: 800;
            margin-bottom: 6px;
            color: #f8fafc;
        }}
        p.sub {{
            color: #94a3b8;
            font-size: 16px;
            margin-bottom: 20px;
        }}
        .grid {{
            display: grid;
            grid-template-columns: 1fr 1fr;
            gap: 28px;
            align-items: center;
            text-align: left;
            margin-bottom: 22px;
        }}
        @media (max-width: 640px) {{
            .grid {{ grid-template-columns: 1fr; text-align: center; }}
        }}
        .qr-box {{
            background: white;
            padding: 16px;
            border-radius: 16px;
            box-shadow: 0 10px 25px rgba(0,0,0,0.3);
            display: inline-block;
        }}
        .qr-box img {{
            width: 230px;
            height: 230px;
            display: block;
            margin: 0 auto;
        }}
        .url-banner {{
            background: #1e293b;
            border: 2px dashed #38bdf8;
            border-radius: 14px;
            padding: 14px 16px;
            margin-bottom: 14px;
            word-break: break-all;
        }}
        .url-banner a {{
            color: #38bdf8;
            font-size: 20px;
            font-weight: 700;
            text-decoration: none;
        }}
        .login-sub {{
            font-size: 13px;
            color: #cbd5e1;
            margin-top: 6px;
        }}
        .login-sub a {{
            font-size: 14px;
            color: #34d399;
        }}
        .steps {{
            list-style: none;
            counter-reset: step-counter;
        }}
        .steps li {{
            position: relative;
            padding-left: 36px;
            margin-bottom: 12px;
            font-size: 15px;
            color: #cbd5e1;
            line-height: 1.4;
        }}
        .steps li::before {{
            content: counter(step-counter);
            counter-increment: step-counter;
            position: absolute;
            left: 0;
            top: 0;
            background: #3b82f6;
            color: white;
            width: 24px;
            height: 24px;
            border-radius: 50%;
            display: flex;
            align-items: center;
            justify-content: center;
            font-size: 12px;
            font-weight: 700;
        }}
        .alt-box {{
            background: rgba(30, 41, 59, 0.75);
            border: 1px solid rgba(148, 163, 184, 0.25);
            border-radius: 14px;
            padding: 12px 16px;
            text-align: left;
            margin-bottom: 18px;
        }}
        .alt-title {{
            font-size: 12px;
            text-transform: uppercase;
            color: #94a3b8;
            margin-bottom: 8px;
            font-weight: 700;
        }}
        .alt-flex {{
            display: flex;
            align-items: center;
            gap: 14px;
            font-size: 14px;
            word-break: break-all;
        }}
        .alt-flex img {{
            width: 68px;
            height: 68px;
            background: #fff;
            padding: 4px;
            border-radius: 8px;
        }}
        .alt-flex a {{
            color: #38bdf8;
            text-decoration: none;
            font-weight: 600;
        }}
        .creds {{
            background: rgba(15, 23, 42, 0.6);
            border-radius: 14px;
            padding: 16px 20px;
            text-align: left;
            margin-top: 10px;
            border: 1px solid rgba(255,255,255,0.08);
        }}
        .creds table {{
            width: 100%;
            border-collapse: collapse;
            font-size: 14px;
        }}
        .creds th {{
            color: #94a3b8;
            font-weight: 600;
            text-align: left;
            padding-bottom: 8px;
            border-bottom: 1px solid rgba(255,255,255,0.1);
        }}
        .creds td {{
            padding: 8px 0;
            color: #e2e8f0;
        }}
        .creds td code {{
            background: #334155;
            padding: 2px 6px;
            border-radius: 4px;
            font-size: 13px;
            color: #f1f5f9;
        }}
        .btn-row {{
            display: flex;
            flex-wrap: wrap;
            justify-content: center;
            gap: 12px;
            margin-top: 18px;
        }}
        .btn {{
            display: inline-block;
            background: #10b981;
            color: white;
            font-weight: 700;
            padding: 12px 24px;
            border-radius: 12px;
            text-decoration: none;
            transition: all 0.2s;
        }}
        .btn:hover {{
            background: #059669;
            transform: translateY(-1px);
        }}
        .btn-blue {{
            background: #2563eb;
        }}
        .btn-blue:hover {{
            background: #1d4ed8;
        }}
        .urdu-text {{
            direction: rtl;
            font-size: 16px;
            color: #38bdf8;
            margin-bottom: 16px;
            line-height: 1.7;
        }}
    </style>
</head>
<body>
    <div class="card">
        <span class="badge">{mode_label}</span>
        <h1>Government Degree College Madyan</h1>
        <p class="sub">College Management System — Classroom Mobile &amp; Wi-Fi Demo ({best_ip}:{port})</p>

        <p class="urdu-text">
            طلباء اور اساتذہ اپنے موبائل کو <strong>موبائل ہاٹ اسپاٹ</strong> یا <strong>لیپ ٹاپ ہاٹ اسپاٹ</strong> (بغیر انٹرنیٹ کے بھی) سے کنیکٹ کریں، کیمرے سے کیو آر کوڈ اسکین کریں یا نیچے دیا گیا لنک براؤزر میں کھولیں:
        </p>

        <div class="grid">
            <div style="text-align: center;">
                <div class="qr-box">
                    <img src="/demo_qr.png" alt="Demo QR Code">
                </div>
                <div style="margin-top: 10px; font-size: 13px; color: #94a3b8;">
                    کیمرے سے اسکین کریں (Scan with phone camera)
                </div>
            </div>

            <div>
                <div class="url-banner">
                    <div style="font-size: 12px; color: #94a3b8; margin-bottom: 4px; text-transform: uppercase;">Direct Wi-Fi URL:</div>
                    <a href="{target_url}" target="_blank">{target_url}</a>
                    <div class="login-sub">Login Page: <a href="{login_url}" target="_blank">{login_url}</a></div>
                </div>

                <ol class="steps">
                    <li><strong>Connect to Hotspot / Wi-Fi:</strong> Join the presenter's Mobile Hotspot or Laptop Hotspot (works even without mobile internet).</li>
                    <li><strong>Scan or Type:</strong> Scan the QR code or type <code>{best_ip}:{port}</code> in Chrome / Safari.</li>
                    <li><strong>Sign In:</strong> Students log in with their Roll No / Registration No to check schedules, attendance &amp; results.</li>
                </ol>
            </div>
        </div>

        {alt_html}

        <div class="creds">
            <table>
                <thead>
                    <tr>
                        <th>Role</th>
                        <th>Username / Roll No</th>
                        <th>Default Password</th>
                    </tr>
                </thead>
                <tbody>
                    <tr>
                        <td><strong>Admin</strong></td>
                        <td><code>admin</code></td>
                        <td><code>Admin@12345</code> (if unchanged)</td>
                    </tr>
                    <tr>
                        <td><strong>HOD (CS)</strong></td>
                        <td><code>zahid.haroon@gdcmadyan.edu.pk</code></td>
                        <td><code>College@123</code></td>
                    </tr>
                    <tr>
                        <td><strong>Teacher (CS)</strong></td>
                        <td><code>fazali.sabooh@gdcmadyan.edu.pk</code></td>
                        <td><code>College@123</code></td>
                    </tr>
                    <tr>
                        <td><strong>Student Portal</strong></td>
                        <td><code>2365052</code> / <code>UOS236500052</code> (your Roll/Reg No)</td>
                        <td><code>College@123</code></td>
                    </tr>
                </tbody>
            </table>
        </div>

        <div class="btn-row">
            <a href="{target_url}" class="btn">Open CollegeMS Website</a>
            <a href="{login_url}" class="btn btn-blue">Open Login Portal</a>
        </div>
    </div>
</body>
</html>
"""
    html_path = os.path.join(wwwroot, "demo.html")
    with open(html_path, "w", encoding="utf-8") as f:
        f.write(html_content)

    print(f" Demo web page generated at: {target_url}/demo.html")
    print("=" * 64)

if __name__ == "__main__":
    main()
