DROPLET_HOST ?= 178.128.162.59
DROPLET_USER ?= root
SSH_KEY ?= $(HOME)/.ssh/chess-deploy
SSH = ssh -i $(SSH_KEY) $(DROPLET_USER)@$(DROPLET_HOST)

.PHONY: logs logs-tail

# Opens Dozzle through an SSH tunnel. Browse to http://localhost:8888 and press Ctrl+C here to close it.
logs:
	@echo "Dozzle: http://localhost:8888 (Ctrl+C to close the tunnel)"
	ssh -i $(SSH_KEY) -N -L 8888:localhost:8888 $(DROPLET_USER)@$(DROPLET_HOST)

# Follows the API's logs in the terminal.
logs-tail:
	$(SSH) "docker compose -f /opt/chess/docker-compose.prod.yml logs -f --tail 100 api"
