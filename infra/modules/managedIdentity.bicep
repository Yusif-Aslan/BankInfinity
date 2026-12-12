// infra/modules/managedIdentity.bicep
@description('Name of the user-assigned identity the container apps and the migrate job pull images with.')
param name string

param location string

@description('Registry the identity is allowed to pull from.')
param registryName string

// Built-in AcrPull role.
var acrPullRoleDefinitionId = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions',
  '7f951dda-4ed3-4680-a7ca-43fe172d538d'
)

resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' existing = {
  name: registryName
}

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: name
  location: location
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, identity.id, acrPullRoleDefinitionId)
  scope: registry
  properties: {
    roleDefinitionId: acrPullRoleDefinitionId
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// A module finishes only when all of its resources have, so everything that reads this output
// deploys after the AcrPull assignment exists.
output id string = identity.id
