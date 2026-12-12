# The compose stack's scheduler: busybox crond plus curl, and tzdata so the schedule runs in $TZ (the curlimages/curl
# image the k3s CronJobs use has no tzdata, so it would run the schedule in UTC without an error).
FROM alpine:3.21
RUN apk add --no-cache curl tzdata
COPY crontab /etc/crontabs/root
COPY --chmod=0755 trigger-sync /usr/local/bin/trigger-sync
CMD ["crond", "-f", "-l", "8"]
