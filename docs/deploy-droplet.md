# Deploying the API to a Droplet

GitHub Actions ([deploy-backend.yml](../.github/workflows/deploy-backend.yml)) builds the backend image, pushes it to `ghcr.io/thecallum/chess-api`, then on the Droplet:

1. Creates `/opt/chess/` and installs Docker if it is missing.
2. Overwrites `/opt/chess/.env` from the `DATABASE_CONNECTION_STRING` secret.
3. Copies [deploy/](../deploy) across, logs in to ghcr.io with the job's token, and runs `docker compose pull && up -d`.
4. Posts to `/api/session` and fails the run if it doesn't get a 204.

It isn't started on its own. [pipeline.yml](../.github/workflows/pipeline.yml) runs the backend, frontend and e2e checks on every push, and calls the deploy workflows (this one and the frontend's) only on `main`, and only if every check passed. To redeploy, use "Re-run all jobs" on the pipeline run.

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

## Rolling back

Images are tagged with the commit SHA. On the Droplet, run `IMAGE_TAG=<sha> docker compose -f /opt/chess/docker-compose.prod.yml up -d`.
