// infra/modules/containerRegistry.bicep
// Deployed on its own before the images are pushed, and again from main.bicep; the default name
// keeps both deployments pointing at the same registry.
@description('Registry name: globally unique, alphanumeric only.')
param name string = 'crbi${uniqueString(resourceGroup().id)}'

param location string

resource registry 'Microsoft.ContainerRegistry/registries@2025-04-01' = {
  name: name
  location: location
  sku: {
    name: 'Basic'
  }
  properties: {
    // Pulls authenticate with the managed identity and pushes with the deploying principal,
    // so the registry needs no admin user or password.
    adminUserEnabled: false
    anonymousPullEnabled: false
  }
}

output name string = registry.name

output loginServer string = registry.properties.loginServer
