# Deploying the API to a Droplet

The whole pipeline is one file, [pipeline.yml](../.github/workflows/pipeline.yml). Its `backend-image` job builds the backend image and pushes it to `ghcr.io/thecallum/chess-api`, then the `backend-deploy` job, on the Droplet:

1. Creates `/opt/chess/` and installs Docker if it is missing.
2. Overwrites `/opt/chess/.env` from the `DATABASE_CONNECTION_STRING` secret.
3. Copies [deploy/](../deploy) across, logs in to ghcr.io with the job's token, and runs `docker compose pull && up -d`.
4. Posts to `/api/session` and fails the run if it doesn't get a 204.

The pipeline runs the backend, frontend and e2e checks on every push. The image and deploy jobs, and the frontend deploy, run only on `main`, and only if every check passed. To redeploy, use "Re-run all jobs" on the pipeline run.

## One-time setup

1. **Droplet.** Any Ubuntu Droplet with 1 GB RAM, in the region nearest the Neon database. Docker is installed by the workflow if missing.
2. **Deploy key.** On your machine run `ssh-keygen -t ed25519 -f ~/.ssh/chess-deploy -N ""`. Append `chess-deploy.pub` to `/root/.ssh/authorized_keys` on the Droplet. The workflow logs in as `root`.
3. **Firewall.** Open ports 22, 80 and 443 (`ufw allow OpenSSH && ufw allow 80,443/tcp && ufw enable`), and the same in any DigitalOcean cloud firewall.
4. **DNS.** An `A` record for `chess-api` pointing at the Droplet IP, set to DNS only in Cloudflare.
5. **GitHub secrets** (repo Settings, Secrets and variables, Actions):
   - `DROPLET_HOST`: the Droplet IP.
   - `DROPLET_USER`: `root`.
   - `DROPLET_SSH_KEY`: the full contents of the private key `~/.ssh/chess-deploy`.
   - `DATABASE_CONNECTION_STRING`: the Neon connection string, as `Host=<neon-host>;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require`. Use Npgsql's key-value format, not Neon's `postgresql://` URL. Write a `$` in a password as `$$`.

## Changing environment variables

The workflow writes `/opt/chess/.env` from the secrets on every deploy, replacing the file. To add a variable, add a secret and a line in the "Write environment file" step. To remove one, delete its line from that step.

## Checking it

- On the Droplet: `docker compose -f /opt/chess/docker-compose.prod.yml logs -f api` and `docker stats`.

## Viewing logs

The `dozzle` container shows live logs for every container in a browser. It listens on the Droplet's loopback only (`127.0.0.1:8888`), so it can't be reached from the internet and has no login of its own. Open it through an SSH tunnel:

```
ssh -L 8888:localhost:8888 root@<droplet-ip>
```

Then browse to http://localhost:8888 while the tunnel is open.

- It only shows what Docker still holds. Each container keeps up to three 10 MB log files (see `x-log-rotation` in [docker-compose.prod.yml](../deploy/docker-compose.prod.yml)), and the history is lost when a container is recreated, which includes every deploy.
- The API writes one JSON object per line outside development, so you can search for a `GameId` or `PlayerId` as text.
- Dozzle can read every container's logs through the Docker socket (mounted read-only). Don't publish its port or put it behind Caddy without adding a login first.
- Port 8888 doesn't need opening in the firewall. Docker bypasses `ufw` for published ports, so it's the `127.0.0.1` binding that keeps it private.

## Rolling back

Images are tagged with the commit SHA. On the Droplet, run `IMAGE_TAG=<sha> docker compose -f /opt/chess/docker-compose.prod.yml up -d`.
