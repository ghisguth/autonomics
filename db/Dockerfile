# The migration image: dbmate plus both migration folders. Run as the schema-migration and blobs-migration Jobs
# (deploy/manifests/autonomics/migration-jobs.yaml). Pinned to dbmate major version 2; bump deliberately.
FROM amacneil/dbmate:2

COPY ./migrations /db/migrations
COPY ./blobs/migrations /db/blobs/migrations
