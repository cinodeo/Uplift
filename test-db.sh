#!/bin/sh
set -eu
password=$(openssl rand -hex 24)
container=$(docker run --rm -d -p 127.0.0.1::5432 -e POSTGRES_PASSWORD="$password" -e POSTGRES_DB=uplift_test postgres:17)
trap 'docker stop "$container" >/dev/null' EXIT
port=$(docker port "$container" 5432/tcp | cut -d: -f2)
until docker exec "$container" pg_isready -h 127.0.0.1 -U postgres -d uplift_test >/dev/null; do sleep 1; done
export UPLIFT_TEST_DB="Host=127.0.0.1;Port=$port;Database=uplift_test;Username=postgres;Password=$password"
"$@"
