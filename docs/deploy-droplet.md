# Deploying the API to a Droplet

GitHub Actions ([deploy-backend.yml](../.github/workflows/deploy-backend.yml)) builds the backend image, pushes it to `ghcr.io/thecallum/chess-api`, copies [deploy/](../deploy) to `/opt/chess/` on the Droplet and runs `docker compose pull && up -d`. It runs on pushes to `main` that touch `backend/` or `deploy/`, and can be started by hand from the Actions tab.

## One-time setup

1. **Droplet.** Docker on Ubuntu image, 1 GB RAM, in the region nearest the Neon database.
2. **Deploy user.** A non-root user in the `docker` group, with `/opt/chess/` owned by it.
   ```
   adduser deploy
   usermod -aG docker deploy
   mkdir -p /opt/chess && chown deploy:deploy /opt/chess
   ```
3. **Deploy key.** On your machine run `ssh-keygen -t ed25519 -f chess-deploy -N ""`. Append `chess-deploy.pub` to `/home/deploy/.ssh/authorized_keys` on the Droplet.
4. **Firewall.** `ufw allow OpenSSH && ufw allow 80,443/tcp && ufw enable`. Add the same ports to any DigitalOcean cloud firewall.
5. **DNS.** An `A` record for `chess-api` pointing at the Droplet IP, set to DNS only in Cloudflare.
6. **Config on the Droplet.** Create `/opt/chess/.env`, never committed:
   ```
   ConnectionStrings__Default=<Neon connection string>
   ```
7. **Pull access.** The ghcr package is private. Create a GitHub personal access token with only `read:packages`, then on the Droplet as `deploy`:
   ```
   echo <token> | docker login ghcr.io -u thecallum --password-stdin
   ```
8. **GitHub secrets** (repo Settings, Secrets and variables, Actions):
   - `DROPLET_HOST`: the Droplet IP.
   - `DROPLET_USER`: `deploy`.
   - `DROPLET_SSH_KEY`: the full contents of the private key `chess-deploy`.

## Checking it

- The workflow's last step posts to `/api/session` and expects 204.
- On the Droplet: `docker compose -f /opt/chess/docker-compose.prod.yml logs -f api` and `docker stats`.

## Rolling back

Images are tagged with the commit SHA. On the Droplet, run `IMAGE_TAG=<sha> docker compose -f docker-compose.prod.yml up -d`.
