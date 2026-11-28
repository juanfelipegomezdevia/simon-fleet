using System;
using System.Collections.Generic;
using System.Text;

namespace Fleet.Domain.Auth
{
    public sealed class JwtOptions
    {
        public required string Secret { get; init; }
        public string Issuer { get; init; } = "simon-fleet";
        public TimeSpan Lifetime { get; init; } = TimeSpan.FromHours(1);

    }
}
