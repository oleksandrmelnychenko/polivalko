#!/bin/sh
set -eu
umask 077
key_dir=$(mktemp -d)
printf '%s' "${PV_CERT_B64:?}" | base64 -d > "$key_dir/current.crt"
printf '%s' "${PV_KEY_B64:?}" | base64 -d > "$key_dir/current.key"
unset PV_KEY_B64 PV_CERT_B64
export DataProtection__CertificateDirectory="$key_dir"
# Npgsql needs a direct session for the pg_trgm startup settings.
quote_pg() { printf '%s' "$1" | sed 's/"/""/g'; }
export ConnectionStrings__PoliValko="Host=\"$(quote_pg "${PGHOST_UNPOOLED:?}")\";Database=\"$(quote_pg "${PGDATABASE:?}")\";Username=\"$(quote_pg "${PGUSER:?}")\";Password=\"$(quote_pg "${PGPASSWORD:?}")\";SSL Mode=VerifyFull;GSS Encryption Mode=Disable;Maximum Pool Size=10"
exec dotnet "$1"
