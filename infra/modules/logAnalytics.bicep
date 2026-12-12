// infra/modules/logAnalytics.bicep
@description('Name of the Log Analytics workspace that receives the container logs.')
param name string

param location string

resource workspace 'Microsoft.OperationalInsights/workspaces@2025-02-01' = {
  name: name
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

output name string = workspace.name
