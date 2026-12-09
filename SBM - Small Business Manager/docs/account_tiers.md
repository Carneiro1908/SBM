# Account tiers

The account tier definitions are stored by the Auth API. They describe subscription and feature-access metadata; they do not replace per-business authorization.

The feature is retained for compatibility with existing account flows. Review `services/auth-api/Models/AccountTierDefinition.cs` and its endpoints before changing a tier or adding a new restriction. Tests should cover both existing accounts and newly assigned accounts.
