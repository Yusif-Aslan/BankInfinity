// infra/modules/migrateJob.bicep
@description('Name of the manually triggered job that applies the EF Core migrations bundle.')
param name string

param location string

param environmentId string

@description('User-assigned identity with AcrPull on the registry.')
param identityId string

param registryLoginServer string

@description('Migrator image, including its tag.')
param image string

@secure()
param postgresConnectionString string

resource job 'Microsoft.App/jobs@2025-01-01' = {
  name: name
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    configuration: {
      triggerType: 'Manual'
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      replicaTimeout: 600
      // A failed migration must fail the deployment, not be retried against a half-migrated schema.
      replicaRetryLimit: 0
      registries: [
        {
          server: registryLoginServer
          identity: identityId
        }
      ]
      secrets: [
        {
          name: 'postgres-connection-string'
          value: postgresConnectionString
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'migrate'
          image: image
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              // Read by the design-time DbContext factory the bundle runs.
              name: 'BANKINFINITY_DESIGN_TIME_CONNECTION'
              secretRef: 'postgres-connection-string'
            }
          ]
        }
      ]
    }
  }
}

output name string = job.name
