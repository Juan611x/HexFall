# HexFall match server (Unity Linux dedicated server player) for ECS Fargate.
#
# The build context is the Linux server build folder, not the repository:
#   docker build -f server/Dockerfile game/Builds/LinuxServer
# (tools/publish_server_image.py does this and pushes the result to ECR.)
#
# Assumption: the Mono Linux server player runs headless on a slim Debian base with only
# ca-certificates added (no GPU, audio or X libraries; the Server subtarget strips them).
# If the container exits at start-up with a missing shared library, add it here.
FROM debian:bookworm-slim

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates \
    && rm -rf /var/lib/apt/lists/* \
    && useradd --system --create-home --uid 10001 hexfall

WORKDIR /opt/hexfall
# COPY from a Windows host drops the execute bit, so set it explicitly.
COPY --chown=hexfall:hexfall . .
RUN chmod +x HexFallServer.x86_64

USER hexfall
EXPOSE 7777

# Arguments are overridable: `docker run <image> -port 9000 -wsPath /other -logFile -`.
# -wsPath must equal matchServer.path in the client's config.json (see docs/DEPLOY.md).
# -logFile - writes the player log to stdout, which the awslogs driver ships to CloudWatch.
ENTRYPOINT ["./HexFallServer.x86_64"]
CMD ["-port", "7777", "-wsPath", "/match", "-logFile", "-"]
