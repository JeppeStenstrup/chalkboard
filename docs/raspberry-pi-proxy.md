# Raspberry Pi Proxy & VPS Deployment Guide

Chalkboard runs **100% of the app, PostgreSQL, dynamic wave scheduler (`Chalkboard.Worker`), NHL scraper, and ESPN NBA injury scraper** on your VPS.

Only `stats.nba.com` blocks cloud/VPS IPs — your old Raspberry Pi acts purely as a lightweight (~25 MB RAM) SOCKS5 relay on your home IP over Tailscale.

---

## 1. Raspberry Pi Setup (5 minutes, works on any Pi)

### A. Install Tailscale on the Pi (and on your VPS)
```bash
curl -fsSL https://tailscale.com/install.sh | sh
sudo tailscale up
tailscale ip -4   # Note this 100.x.y.z IP
```

### B. Install & run `microsocks` (bound ONLY to the Tailscale IP!)
```bash
sudo apt-get update && sudo apt-get install -y microsocks
```

Create `/etc/systemd/system/microsocks.service` (replace `100.x.y.z` with your Pi's Tailscale IP):
```ini
[Unit]
Description=Microsocks SOCKS5 proxy over Tailscale for Chalkboard NBA scraper
After=network-online.target tailscaled.service
Wants=network-online.target

[Service]
ExecStart=/usr/bin/microsocks -i 100.x.y.z -p 1080
Restart=always
RestartSec=5
User=nobody

[Install]
WantedBy=multi-user.target
```

Enable and start it:
```bash
sudo systemctl daemon-reload
sudo systemctl enable --now microsocks
sudo systemctl status microsocks
```

### C. Verify from your VPS
```bash
curl --socks5-hostname 100.x.y.z:1080 https://api.ipify.org
```
That should print your **home IP**, not your VPS IP.

---

## 2. Deploy Chalkboard on the VPS

```bash
cd deploy
cp .env.example .env
# Edit .env with your POSTGRES_PASSWORD, CHALKBOARD_NBA_PROXY=socks5h://100.x.y.z:1080, and CHALKBOARD_INGEST_API_KEY
docker compose up -d --build
```

Then open `/admin` on your phone (behind Caddy/Nginx HTTPS) to see:
- Live NBA & NHL worker health + proxy status
- Today's dynamic game-day waves
- PostgreSQL row counts & recent run logs
- One-tap manual sync / pause controls

---

## 3. Querying PostgreSQL Safely from Your Laptop

Postgres is bound to `127.0.0.1:5432` on the VPS (never exposed to the internet). Open an SSH tunnel:

```bash
ssh -L 5433:127.0.0.1:5432 user@your-vps
```

Then connect with `psql`, DataGrip, or DBeaver to `localhost:5433` (`database=chalkboard`).

*(Optional)* Create a read-only SQL role for safe ad-hoc queries:
```sql
CREATE ROLE chalkboard_ro LOGIN PASSWORD 'pick-a-readonly-password';
GRANT CONNECT ON DATABASE chalkboard TO chalkboard_ro;
GRANT USAGE ON SCHEMA public TO chalkboard_ro;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO chalkboard_ro;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO chalkboard_ro;
```
