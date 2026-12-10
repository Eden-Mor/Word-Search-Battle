# Postgres with the API's tables created on first start.
#
# The init script is baked into the image instead of bind-mounted because the
# stack is deployed through a remote Docker context: a bind mount's source path
# is looked up on the server, where this repository does not exist, while a
# build context is uploaded over the SSH connection.
#
# Pinned to a major version on purpose: a new major cannot read an older one's
# data directory, so moving to 18 is a dump and restore, never a tag bump.
FROM postgres:17
COPY init-db.sql /docker-entrypoint-initdb.d/10-init-db.sql
