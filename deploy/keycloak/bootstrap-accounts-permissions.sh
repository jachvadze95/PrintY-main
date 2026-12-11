#!/bin/sh
# Fine-grained admin permissions (v2) for the printx-accounts service account (ADR 0025, option 7A).
#
# What it sets up in the `printverse` realm, so that the service account can map the `creator` realm role and nothing else:
#   1. turns on admin permissions for the realm (creates the `admin-permissions` client);
#   2. a Role policy for the realm role `printx-accounts-delegate`, which only the service account user holds;
#   3. permission `printx-accounts-users`: scope `map-roles` on all Users, for that policy (no `view`: it cannot read a profile);
#   4. permission `printx-accounts-map-creator`: scope `map-role` on the Role `creator` only, for that policy.
# No other permission exists, so mapping any other role, resetting a password, or deleting a user is refused (403).
#
# The realm import cannot carry these: the permissions are rows of the `admin-permissions` client that Keycloak creates when
# admin permissions are switched on, so they are created through the Admin REST API, here. Idempotent: run it after every
# Keycloak start or deploy; anything already there is left alone. Needs only sh, curl, grep and cut.
#
# Environment:
#   KEYCLOAK_URL             base URL of Keycloak, e.g. http://keycloak:8080 (no realm path)
#   KEYCLOAK_ADMIN           master realm admin user (default: admin)
#   KEYCLOAK_ADMIN_PASSWORD  its password (required; never commit it)
#   KEYCLOAK_REALM           default: printverse
set -eu

KEYCLOAK_URL="${KEYCLOAK_URL:?KEYCLOAK_URL is required}"
KEYCLOAK_ADMIN="${KEYCLOAK_ADMIN:-admin}"
KEYCLOAK_ADMIN_PASSWORD="${KEYCLOAK_ADMIN_PASSWORD:?KEYCLOAK_ADMIN_PASSWORD is required}"
REALM="${KEYCLOAK_REALM:-printverse}"

# The ids pinned in deploy/keycloak/printverse-realm.json (and KeycloakAdminOptions.DefaultCreatorRoleId).
CREATOR_ROLE_ID="b6d3c1a2-5f47-4e8b-9a10-2c7e4d8f1a36"
DELEGATE_ROLE_ID="7e2f4a9c-1d83-4b65-a0c7-3f9d6e5b8a12"
POLICY="printx-accounts-delegate"

# First string value of a JSON key in the input: json_first id.
json_first() { grep -o "\"$1\":\"[^\"]*\"" | head -n 1 | cut -d '"' -f 4; }

# Secrets stay out of argv (visible in `ps`): the password is in a curl config file, the bearer token in a header file,
# both mode 0600 in a private directory that is removed on exit.
#
# A CR or LF in the user name or password would end the line in the curl config file and start another option, so both are rejected.
nl="$(printf '\nX')"; nl="${nl%X}"
cr="$(printf '\rX')"; cr="${cr%X}"
case "$KEYCLOAK_ADMIN$KEYCLOAK_ADMIN_PASSWORD" in
  *"$nl"* | *"$cr"*)
    echo "bootstrap: KEYCLOAK_ADMIN and KEYCLOAK_ADMIN_PASSWORD must not contain a carriage return or a line feed" >&2
    exit 1
    ;;
esac
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
trap 'rm -rf "$WORK"; exit 130' INT
trap 'rm -rf "$WORK"; exit 143' TERM
chmod 700 "$WORK"
umask 077
# In a quoted curl config value a backslash and a double quote are escaped.
cfg_escape() { printf '%s' "$1" | sed 's/\\/\\\\/g; s/"/\\"/g'; }
{
  echo 'data-urlencode = "grant_type=password"'
  echo 'data-urlencode = "client_id=admin-cli"'
  printf 'data-urlencode = "username=%s"\n' "$(cfg_escape "$KEYCLOAK_ADMIN")"
  printf 'data-urlencode = "password=%s"\n' "$(cfg_escape "$KEYCLOAK_ADMIN_PASSWORD")"
} > "$WORK/token.conf"

# The master realm token; Keycloak may still be importing the realm, so wait for it.
TOKEN=""
tries=0
while [ -z "$TOKEN" ]; do
  TOKEN="$(curl -s -K "$WORK/token.conf" "$KEYCLOAK_URL/realms/master/protocol/openid-connect/token" | json_first access_token || true)"
  if [ -z "$TOKEN" ]; then
    tries=$((tries + 1))
    if [ "$tries" -ge 90 ]; then
      echo "bootstrap: no admin token from $KEYCLOAK_URL after 90 tries" >&2
      exit 1
    fi
    sleep 2
  fi
done
printf 'header = "Authorization: Bearer %s"\n' "$TOKEN" > "$WORK/auth.conf"

# api METHOD PATH [curl args]: fails (non-zero) on an HTTP error.
api() {
  method="$1"; path="$2"; shift 2
  curl -sS -f -K "$WORK/auth.conf" -X "$method" -H "Content-Type: application/json" "$@" "$KEYCLOAK_URL/admin/realms/$REALM$path"
}

# The realm import creates the realm asynchronously with the container: wait until it answers.
tries=0
until curl -s -f -K "$WORK/auth.conf" "$KEYCLOAK_URL/admin/realms/$REALM" > /dev/null; do
  tries=$((tries + 1))
  if [ "$tries" -ge 90 ]; then
    echo "bootstrap: realm $REALM not found at $KEYCLOAK_URL" >&2
    exit 1
  fi
  sleep 2
done

echo "bootstrap: enabling admin permissions in realm $REALM"
api PUT "" -d '{"adminPermissionsEnabled":true}' > /dev/null

CLIENT_ID="$(api GET "/clients?clientId=admin-permissions" | json_first id)"
if [ -z "$CLIENT_ID" ]; then
  echo "bootstrap: the admin-permissions client does not exist" >&2
  exit 1
fi
AUTHZ="/clients/$CLIENT_ID/authz/resource-server"

# exists KIND-PATH NAME: true when the policy or permission is there already.
exists() { api GET "$1?name=$2&first=0&max=100" | grep -q "\"name\":\"$2\""; }

if exists "$AUTHZ/policy" "$POLICY"; then
  echo "bootstrap: policy $POLICY exists"
else
  echo "bootstrap: creating policy $POLICY"
  api POST "$AUTHZ/policy/role" -d "{\"name\":\"$POLICY\",\"logic\":\"POSITIVE\",\"roles\":[{\"id\":\"$DELEGATE_ROLE_ID\"}]}" > /dev/null
fi

# add_permission NAME JSON-BODY-WITHOUT-NAME
add_permission() {
  if exists "$AUTHZ/permission/scope" "$1"; then
    echo "bootstrap: permission $1 exists"
  else
    echo "bootstrap: creating permission $1"
    api POST "$AUTHZ/permission/scope" -d "{\"name\":\"$1\",$2}" > /dev/null
  fi
}

# map-roles lets it map roles to a user, any user as it is not known in advance. No `view`: the adapter posts to the user id it
# already has and never searches, so the service account cannot read a profile.
add_permission "printx-accounts-users" "\"resourceType\":\"Users\",\"scopes\":[\"map-roles\"],\"policies\":[\"$POLICY\"]"
# map-role on the creator role alone: no permission exists for any other role, so any other role is refused.
add_permission "printx-accounts-map-creator" "\"resourceType\":\"Roles\",\"scopes\":[\"map-role\"],\"resources\":[\"$CREATOR_ROLE_ID\"],\"policies\":[\"$POLICY\"]"

echo "bootstrap: done"
