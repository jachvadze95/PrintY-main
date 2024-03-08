// Copyright (c) Brock Allen & Dominick Baier. All rights reserved.
// Licensed under the Apache License, Version 2.0. See LICENSE in the project root for license information.

using IdentityServer4.Models;
using System.Collections.Generic;

namespace Identity
{
    //Node: Need to Know How this is Configured
    public static class Config
    {
        public static IEnumerable<IdentityResource> IdentityResources =>
                   new IdentityResource[]
                   {
                    new IdentityResources.OpenId(),
                    new IdentityResources.Profile(),
                   };

        public static IEnumerable<ApiResource> ApiResources =>
            new ApiResource[]
            {
                new ApiResource("webapi", "Web API Gateway", new[] { "role", "admin", "user" })
                {
                    Scopes = { "webapi.read", "webapi.write" }
                },
            };

        public static IEnumerable<ApiScope> ApiScopes =>
            new ApiScope[]
            {
                new ApiScope("webapi.read", "Read access to Web API Gateway"),
                new ApiScope("webapi.write", "Write access to Web API Gateway"),
            };

        public static IEnumerable<Client> Clients =>
            new Client[]
            {
            // Main Front Vue.js SPA Client
            new Client
            {
                ClientId = "vuejs_client",
                AllowedGrantTypes = GrantTypes.Code,
                RequireClientSecret = false,
                RedirectUris = { "https://vueapp/callback" },
                PostLogoutRedirectUris = { "https://vueapp" },
                AllowedCorsOrigins = { "https://vueapp" },
                AllowedScopes = { "openid", "profile", "webapi.read", "webapi.write" },
                RequirePkce = true,
                AllowAccessTokensViaBrowser = true
            },

            // WebAPI Gateway Client
            new Client
            {
                ClientId = "webapi_gateway",
                ClientSecrets = { new Secret("hanuuyurebsheteslo@192837465".Sha256()) },
                AllowedGrantTypes = GrantTypes.ClientCredentials,
                AllowedScopes = { "webapi.read", "webapi.write" }
            }
        };
    }
}