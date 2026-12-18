// Wire types mirroring Autonomics.Models (C#). They are locked to wireContract.json, which a C# test compares with the
// models and wireContract.test.ts compares with these types. After changing a DTO or enum, follow the `cp` command the
// C# test WireContractTests prints, then `make format`.

export const ACTIVITY_KINDS = ["other", "run", "strength", "swim"] as const;
export type ActivityKind = (typeof ACTIVITY_KINDS)[number];

export const DAY_TAGS = ["illness", "travel", "alcohol", "injury", "race", "fast"] as const;
export type DayTag = (typeof DAY_TAGS)[number];

export const DEPENDENCY_STATUSES = ["notConfigured", "reachable", "unreachable"] as const;
export type DependencyStatus = (typeof DEPENDENCY_STATUSES)[number];

export const DIGEST_TOPICS = ["hrv", "restingHr", "load", "longRun", "weight"] as const;
export type DigestTopic = (typeof DIGEST_TOPICS)[number];

export const FITINDEX_KINDS = ["scale", "tape"] as const;
export type FitIndexKind = (typeof FITINDEX_KINDS)[number];

export const GARMIN_CONNECTION_STATUSES = ["notConfigured", "connected", "expired", "mfaPending", "failed"] as const;
export type GarminConnectionStatus = (typeof GARMIN_CONNECTION_STATUSES)[number];

export const HR_ZONE_METHODS = ["percentMax", "hrr", "garmin"] as const;
export type HrZoneMethod = (typeof HR_ZONE_METHODS)[number];

export const HYPOTHESIS_FIT_FAILURES = ["none", "insufficientData", "constantPredictor"] as const;
export type HypothesisFitFailure = (typeof HYPOTHESIS_FIT_FAILURES)[number];

export const HYPOTHESIS_SERIES = [
	"vo2MaxChange",
	"leanRatioChange",
	"sleepScore",
	"sleepDurationHours",
	"hrvLastNight",
	"loadAerobicHigh",
	"loadAerobicHigh3WeekMean",
	"loadAnaerobic",
	"acwr",
	"restingHrChange",
	"hrvChange",
	"totalLoad",
	"weightLossWeek",
	"stressAvg",
	"steps",
] as const;
export type HypothesisSeries = (typeof HYPOTHESIS_SERIES)[number];

export const HYPOTHESIS_VERDICTS = ["holds", "suggestive", "weak", "noEffect", "insufficientData"] as const;
export type HypothesisVerdict = (typeof HYPOTHESIS_VERDICTS)[number];

export const LEAN_MASS_STATUSES = ["unknown", "ok", "nearFloor", "losingLean", "belowFloor"] as const;
export type LeanMassStatus = (typeof LEAN_MASS_STATUSES)[number];

export const REPROCESS_SCOPES = ["daily", "body", "activities"] as const;
export type ReprocessScope = (typeof REPROCESS_SCOPES)[number];

export const RUN_COMPARISON_BASES = ["peak", "steadyState", "heartRate"] as const;
export type RunComparisonBasis = (typeof RUN_COMPARISON_BASES)[number];

export const RUN_COMPARISON_VERDICTS = ["insufficientData", "improving", "regressing", "easierAtSlowerPace", "mixed"] as const;
export type RunComparisonVerdict = (typeof RUN_COMPARISON_VERDICTS)[number];

export const SYNC_RUN_STATUSES = ["running", "succeeded", "partial", "failed", "skipped", "stub"] as const;
export type SyncRunStatus = (typeof SYNC_RUN_STATUSES)[number];

export const SYNC_TRIGGERS = ["schedule", "manual", "catchUp", "backfill"] as const;
export type SyncTrigger = (typeof SYNC_TRIGGERS)[number];

export const THROTTLE_CONDITIONS = ["unknown", "green", "red"] as const;
export type ThrottleCondition = (typeof THROTTLE_CONDITIONS)[number];

export const THROTTLE_VERDICTS = ["fired", "clear", "noData"] as const;
export type ThrottleVerdict = (typeof THROTTLE_VERDICTS)[number];

export const VO2_PHASE_KINDS = ["improvement", "decline", "plateau"] as const;
export type Vo2PhaseKind = (typeof VO2_PHASE_KINDS)[number];

export const WEEKLY_REVIEW_METRICS = ["totalLoad", "runDistanceKm", "strengthSessions", "hrvLastNightMs", "sleepS", "weightKg"] as const;
export type WeeklyReviewMetric = (typeof WEEKLY_REVIEW_METRICS)[number];

export const WEIGHT_BAND_POSITIONS = ["unknown", "below", "inBand", "above"] as const;
export type WeightBandPosition = (typeof WEIGHT_BAND_POSITIONS)[number];

export const WORKOUT_TYPES = ["threshold", "intervals", "vo2max", "sprint", "longZ2", "baseRecovery", "trail", "treadmill", "other"] as const;
export type WorkoutType = (typeof WORKOUT_TYPES)[number];

export interface StatusResponse {
	application: string;
	version: string;
	commit: string | null;
	environment: string;
	serverTimeUtc: string;
	database: DependencyStatus;
	blobDatabase: DependencyStatus;
	timeZone: string;
	today: string;
	nextScheduledSyncAt: string;
}

export interface GarminAuthStatusResponse {
	status: GarminConnectionStatus;
	updatedAt: string | null;
	lastError: string | null;
}

export interface GarminLoginRequest {
	password: string;
}

export interface GarminMfaRequest {
	challengeId: string;
	code: string;
}

export interface GarminLoginResponse {
	status: GarminConnectionStatus;
	challengeId: string | null;
	challengeExpiresAt: string | null;
}

export interface SyncRunDto {
	id: number;
	trigger: SyncTrigger;
	status: SyncRunStatus;
	startedAt: string;
	finishedAt: string | null;
	dailyUpserts: number;
	activitiesAdded: number;
	error: string | null;
	windowFrom: string | null;
	windowTo: string | null;
	resumeFrom: string | null;
	failures: number;
	failedEndpoints: SyncFailedEndpointDto[];
	failedSteps: SyncFailedStepDto[];
	coolDownUntil: string | null;
}

export interface SyncFailedEndpointDto {
	section: string;
	name: string;
	failed: number;
}

export interface SyncFailedStepDto {
	endpoint: string;
	day: string | null;
	kind: string;
	status: number | null;
}

export interface ThrottleSettings {
	minimumSignals: number;
	baselineDays: number;
	baselineGapDays: number;
	baselineExcludedTags: DayTag[];
	minimumBaselineDays: number;
	hrvAverageDays: number;
	hrvSdMultiplier: number;
	hrvStatusDays: number;
	hrvStatusMinimumDays: number;
	sleepAverageDays: number;
	sleepFloorPercentile: number;
	readinessAverageDays: number;
	readinessFloorPercentile: number;
	shortSleepHours: number;
	shortSleepNights: number;
	hrvFallingDays: number;
	hrvFallingSdMultiplier: number;
	hrvIntervalsFloorMs: number | null;
}

export interface ThrottleShortSleepDto {
	verdict: ThrottleVerdict;
	shortestSleepS: number | null;
	nightsInWindow: number;
}

export interface ThrottleHrvFallingDto {
	verdict: ThrottleVerdict;
	previousValue: number | null;
	dropThreshold: number | null;
	lastNightMs: number | null;
}

export interface ThrottleSignalDto {
	verdict: ThrottleVerdict;
	value: number | null;
	baseline: number | null;
	threshold: number | null;
	baselineCount: number;
	previousValue: number | null;
	lowStatusDays: number | null;
}

export interface ThrottleDayDto {
	date: string;
	condition: ThrottleCondition;
	directive: string | null;
	hrv: ThrottleSignalDto;
	sleep: ThrottleSignalDto;
	readiness: ThrottleSignalDto;
	shortSleep: ThrottleShortSleepDto;
	hrvFalling: ThrottleHrvFallingDto;
	latestOvernightDate: string | null;
	trainingCalendar: TrainingCalendarDayDto | null;
}

export interface RunClassificationRule {
	name: string;
	workoutType: WorkoutType;
	typeKeys: string[];
	minDistanceM: number | null;
	maxDistanceM: number | null;
	minDurationS: number | null;
	maxDurationS: number | null;
	minElevationGainMPerKm: number | null;
	maxElevationGainMPerKm: number | null;
	zone: number | null;
	minZoneS: number | null;
	structuredWorkout: boolean | null;
	namePattern: string | null;
}

export interface RunRouteRule {
	name: string;
	namePattern: string | null;
	minElevationGainM: number | null;
	maxElevationGainM: number | null;
}

export interface RunClassificationSettings {
	cadenceLockHrBpm: number;
	cadenceLockPaceSPerKm: number;
	z2MaxAvgHrBpm: number;
	z2MaxZ4Min: number;
	rules: RunClassificationRule[];
	routes: RunRouteRule[];
}

export interface TargetSettings {
	weightMinKg: number | null;
	weightMaxKg: number | null;
	leanMassFloorKg: number | null;
	plannedQualityRunsPerWeek: number;
	plannedLongRunsPerWeek: number;
	plannedStrengthSessionsMin: number;
	plannedStrengthSessionsPerWeek: number;
}

export interface StrengthExerciseSetting {
	exercise: string;
	minReps: number;
	maxReps: number;
	incrementKg: number | null;
}

export interface StrengthSettings {
	exercises: StrengthExerciseSetting[];
}

export const TRAINING_WEEK_TYPES = ["build", "deload", "push", "test"] as const;
export type TrainingWeekType = (typeof TRAINING_WEEK_TYPES)[number];

export interface TrainingBlockSetting {
	name: string;
	startDate: string;
	endDate: string;
	retestDate: string | null;
	waveWeeks: TrainingWeekType[] | null;
}

export interface TrainingCalendarDayDto {
	blockName: string;
	weekNumber: number;
	weekType: TrainingWeekType;
	retestDate: string | null;
	daysUntilRetest: number | null;
}

export interface TrainingCalendarSettings {
	blocks: TrainingBlockSetting[];
}

export interface SettingsDto {
	throttle: ThrottleSettings;
	runClassification: RunClassificationSettings;
	targets: TargetSettings;
	strength: StrengthSettings;
	trainingCalendar: TrainingCalendarSettings;
	updatedAt: string | null;
}

export interface HrZoneProfileDto {
	id: number;
	validFrom: string;
	method: HrZoneMethod;
	maxHrBpm: number;
	restingHrBpm: number;
	z1Floor: number;
	z2Floor: number;
	z3Floor: number;
	z4Floor: number;
	z5Floor: number;
	note: string | null;
}

export interface NewHrZoneProfile {
	validFrom: string;
	method: HrZoneMethod;
	maxHrBpm: number;
	restingHrBpm: number;
	z1Floor: number | null;
	z2Floor: number | null;
	z3Floor: number | null;
	z4Floor: number | null;
	z5Floor: number | null;
	note: string | null;
}

export interface ReprocessRequest {
	from: string | null;
	to: string | null;
	scope: ReprocessScope | null;
}

export interface ReprocessResponse {
	from: string | null;
	to: string | null;
	dailyWellnessRows: number | null;
	bodyMeasurementRows: number | null;
	activityRows: number | null;
}

export interface SyncBackfillRequest {
	from: string;
}

export interface FitIndexUploadResponse {
	uploadId: number;
	kind: FitIndexKind;
	filename: string;
	sha256: string;
	alreadyStored: boolean;
	readings: number;
	bodyMeasurementRows: number;
}

export interface Vo2RangeDto {
	first: number | null;
	firstDate: string | null;
	latest: number | null;
	latestDate: string | null;
	change: number | null;
}

export interface SummaryResponse {
	from: string;
	to: string;
	days: number;
	daysWithData: number;
	vo2Max: Vo2RangeDto;
	hrvLastNightMsAvg: number | null;
	restingHrBpmAvg: number | null;
	sleepScoreAvg: number | null;
	readinessScoreAvg: number | null;
	stressAvg: number | null;
	runSessions: number;
	runDistanceKm: number;
	runTimeS: number;
	strengthSessions: number;
	swimSessions: number;
	totalLoad: number;
	trainingCalendar: TrainingCalendarDayDto | null;
}

export interface WeeklyWellnessDto {
	restingHrBpm: number | null;
	hrvLastNightMs: number | null;
	stressAvg: number | null;
	sleepScore: number | null;
	readinessScore: number | null;
	bodyBatteryCharged: number | null;
	bodyBatteryDrained: number | null;
	loadAerobicLow: number | null;
	loadAerobicHigh: number | null;
	loadAnaerobic: number | null;
	steps: number | null;
	activeKcal: number | null;
	vigorousMinutes: number | null;
	sleepS: number | null;
	vo2Max: number | null;
}

export interface WeeklyTrainingDto {
	runSessions: number;
	runDistanceKm: number;
	runTimeS: number;
	strengthSessions: number;
	swimSessions: number;
	swimDistanceM: number;
	totalLoad: number;
}

export interface WeeklyBodyDto {
	weightKg: number | null;
	bmi: number | null;
	bodyFatPercent: number | null;
	fatFreeKg: number | null;
	subcutaneousFatPercent: number | null;
	visceralFat: number | null;
	bodyWaterPercent: number | null;
	skeletalMusclePercent: number | null;
	muscleMassKg: number | null;
	boneMassKg: number | null;
	proteinPercent: number | null;
	bmrKcal: number | null;
	metabolicAge: number | null;
	neckCm: number | null;
	shoulderCm: number | null;
	chestCm: number | null;
	waistCm: number | null;
	abdomenCm: number | null;
	hipCm: number | null;
	bicepsLeftCm: number | null;
	bicepsRightCm: number | null;
	thighLeftCm: number | null;
	thighRightCm: number | null;
	calfLeftCm: number | null;
	calfRightCm: number | null;
	waistHipRatio: number | null;
}

/** How one complete week did against the weekly template; null while the week is in progress or clipped. */
export interface WeeklyAdherenceDto {
	qualityRuns: number;
	plannedQualityRuns: number;
	longRuns: number;
	compliantLongRuns: number;
	plannedLongRuns: number;
	strengthSessions: number;
	plannedStrengthMin: number;
	plannedStrengthSessions: number;
	slotsMet: number;
	slotsTotal: number;
}

export interface WeeklyRollupDto {
	weekStart: string;
	from: string;
	to: string;
	days: number;
	daysWithData: number;
	wellness: WeeklyWellnessDto;
	training: WeeklyTrainingDto;
	adherence: WeeklyAdherenceDto | null;
	body: WeeklyBodyDto;
}

export interface DigestObservationDto {
	topic: DigestTopic;
	text: string;
	value: number;
	baseline: number;
}

export interface WeeklyReviewMetricDto {
	metric: WeeklyReviewMetric;
	value: number | null;
	change: number | null;
	mean: number | null;
}

export interface WeeklyReviewDto {
	weekStart: string;
	baselineWeeks: number;
	metrics: WeeklyReviewMetricDto[];
}

export interface WeeklyResponse {
	from: string;
	to: string;
	weeks: WeeklyRollupDto[];
	digestWeekStart: string | null;
	digest: DigestObservationDto[];
	review: WeeklyReviewDto | null;
}

export interface RunComparisonSessionDto {
	activityId: number;
	date: string;
	typeKey: string | null;
	workoutRule: string | null;
	hrSource: string;
	hrSourceFlagged: boolean;
	distanceKm: number | null;
	durationS: number | null;
	avgPaceSPerKm: number | null;
	fastest1kS: number | null;
	fastest5kS: number | null;
	avgHrBpm: number | null;
	maxHrBpm: number | null;
	z4Min: number | null;
	avgRespiration: number | null;
	avgPowerW: number | null;
	wPerBpm: number | null;
	decouplingPercent: number | null;
	cadenceLockExcludedMin: number | null;
	z2ComplianceFlag: string | null;
	trainingLoad: number | null;
}

export interface RunComparisonDeltaDto {
	windowSize: number;
	firstFrom: string;
	firstTo: string;
	lastFrom: string;
	lastTo: string;
	avgPaceSPerKm: number | null;
	fastest1kS: number | null;
	fastest5kS: number | null;
	avgHrBpm: number | null;
	maxHrBpm: number | null;
	z4Min: number | null;
	avgRespiration: number | null;
	avgPowerW: number | null;
	wPerBpm: number | null;
	trainingLoad: number | null;
}

export interface RunWorkoutGroupDto {
	workoutType: WorkoutType;
	route: string | null;
	basis: RunComparisonBasis;
	sessions: RunComparisonSessionDto[];
	deltas: RunComparisonDeltaDto | null;
	verdict: RunComparisonVerdict;
	verdictSummary: string | null;
}

export interface RunComparisonsResponse {
	from: string;
	to: string;
	totalRuns: number;
	groups: RunWorkoutGroupDto[];
}

export interface StrengthSessionDto {
	activityId: number;
	date: string;
	durationS: number | null;
	movingS: number | null;
	sets: number | null;
	reps: number | null;
	tonnageKg: number | null;
	avgHrBpm: number | null;
	maxHrBpm: number | null;
	anaerobicTe: number | null;
	trainingLoad: number | null;
}

export interface StrengthCellDto {
	activityId: number;
	performed: boolean;
	sets: number | null;
	reps: number | null;
	maxWeightKg: number | null;
	volumeKg: number | null;
	outlier: boolean;
}

export const STRENGTH_ADVICE_VERDICTS = ["addLoad", "hold", "tooLight"] as const;
export type StrengthAdviceVerdict = (typeof STRENGTH_ADVICE_VERDICTS)[number];

export interface StrengthAdviceSetDto {
	reps: number;
	weightKg: number | null;
}

export interface StrengthAdviceDto {
	verdict: StrengthAdviceVerdict;
	minReps: number;
	maxReps: number;
	incrementKg: number | null;
	suggestedWeightKg: number | null;
	sessionActivityId: number;
	sessionDate: string;
	workingSets: StrengthAdviceSetDto[];
	warmupSetsIgnored: number;
}

export interface StrengthExerciseDto {
	exercise: string;
	cells: StrengthCellDto[];
	firstThirdKg: number | null;
	lastThirdKg: number | null;
	deltaKg: number | null;
	advice: StrengthAdviceDto | null;
}

export interface StrengthRoutineDto {
	routine: string;
	sessions: StrengthSessionDto[];
	exercises: StrengthExerciseDto[];
}

export interface StrengthResponse {
	from: string;
	to: string;
	sessions: number;
	spanDays: number;
	sessionsPerWeek: number | null;
	plannedSessionsPerWeek: number;
	plannedSessions: number;
	compliancePercent: number | null;
	totalTonnageKg: number | null;
	setsPerWeek: number | null;
	workMinutesPerWeek: number | null;
	routines: StrengthRoutineDto[];
}

export interface ActivityExerciseDto {
	exercise: string;
	sets: number | null;
	reps: number | null;
	maxWeightKg: number | null;
}

export interface ActivityDto {
	activityId: number;
	date: string;
	startTimeLocal: string;
	kind: ActivityKind;
	typeKey: string | null;
	workoutType: string | null;
	distanceM: number | null;
	durationS: number | null;
	movingS: number | null;
	avgPaceSPerKm: number | null;
	elevationGainM: number | null;
	avgHrBpm: number | null;
	maxHrBpm: number | null;
	avgPowerW: number | null;
	avgRespiration: number | null;
	aerobicTe: number | null;
	anaerobicTe: number | null;
	trainingLoad: number | null;
	fastest1kS: number | null;
	fastest5kS: number | null;
	wPerBpm: number | null;
	decouplingPercent: number | null;
	hrSource: string;
	z1Min: number | null;
	z2Min: number | null;
	z3Min: number | null;
	z4Min: number | null;
	z5Min: number | null;
	sets: number | null;
	reps: number | null;
	tonnageKg: number | null;
	exercises: ActivityExerciseDto[];
}

export interface ActivitiesResponse {
	from: string;
	to: string;
	activities: ActivityDto[];
}

export interface ActivityDetailDto {
	activity: ActivityDto;
	workoutRule: string | null;
	workoutTypeOverridden: boolean;
	zoneProfile: HrZoneProfileDto | null;
	zones: ActivityZoneDto[];
	strengthExercises: ActivityStrengthExerciseDto[] | null;
}

/** The body of `PUT /api/activities/{activityId}/workout-type`: the run's new manual workout type, or `null` to clear the override. */
export interface WorkoutTypeOverrideRequest {
	workoutType: WorkoutType | null;
}

export interface ActivityZoneDto {
	zone: number;
	floorBpm: number;
	ceilingBpm: number | null;
	minutes: number;
	percent: number | null;
}

export interface ActivityStrengthExerciseDto {
	exercise: string;
	sets: ActivityStrengthSetDto[];
}

export interface ActivityStrengthSetDto {
	setNumber: number;
	reps: number | null;
	weightKg: number | null;
	durationS: number | null;
	topSet: boolean;
}

export interface DayTagsDto {
	date: string;
	tags: DayTag[];
}

export interface DayTagsRequest {
	tags: DayTag[] | null;
}

export interface DailyWellnessDto {
	date: string;
	bpSystolic: number | null;
	bpDiastolic: number | null;
	restingHrBpm: number | null;
	maxHrBpm: number | null;
	spo2AvgPercent: number | null;
	spo2LowestPercent: number | null;
	spo2SleepAvgPercent: number | null;
	respirationWakingAvg: number | null;
	respirationSleepAvg: number | null;
	readinessScore: number | null;
	recoveryTimeH: number | null;
	hrvLastNightMs: number | null;
	hrv7dAvgMs: number | null;
	hrvStatus: string | null;
	hrvBaselineLowUpperMs: number | null;
	hrvBaselineBalancedLowMs: number | null;
	hrvBaselineBalancedUpperMs: number | null;
	sleepScore: number | null;
	sleepS: number | null;
	sleepDeepPercent: number | null;
	sleepRemPercent: number | null;
	sleepStressAvg: number | null;
	stressAvg: number | null;
	bodyBatteryCharged: number | null;
	bodyBatteryDrained: number | null;
	vo2Max: number | null;
	fitnessAge: number | null;
	heatAcclimationPercent: number | null;
	altitudeAcclimationPercent: number | null;
	loadAerobicLow: number | null;
	loadAerobicHigh: number | null;
	loadAnaerobic: number | null;
	loadAerobicLowTargetMin: number | null;
	loadAerobicLowTargetMax: number | null;
	loadAerobicHighTargetMin: number | null;
	loadAerobicHighTargetMax: number | null;
	loadAnaerobicTargetMin: number | null;
	loadAnaerobicTargetMax: number | null;
	loadBalanceFeedback: string | null;
	acwr: number | null;
	acuteLoad: number | null;
	chronicLoad: number | null;
	acuteLoadOptimalMin: number | null;
	acuteLoadOptimalMax: number | null;
	acwrStatus: string | null;
	trainingStatus: number | null;
	fitnessTrend: number | null;
	steps: number | null;
	stepGoal: number | null;
	vigorousMinutes: number | null;
	activeKcal: number | null;
	bmrKcal: number | null;
	hydrationMl: number | null;
	sweatLossMl: number | null;
}

export interface WellnessResponse {
	from: string;
	to: string;
	metrics: string[];
	days: DailyWellnessDto[];
	vo2Trend: Vo2TrendDto | null;
}

export interface Vo2TrendDto {
	days: Vo2TrendDayDto[];
	phases: Vo2PhaseDto[];
}

export interface Vo2TrendDayDto {
	date: string;
	vo2Max: number | null;
	rollingMean: number;
	slope: number;
}

export interface Vo2PhaseDto {
	kind: Vo2PhaseKind;
	start: string;
	end: string;
	days: number;
	startMean: number;
	endMean: number;
	change: number;
	loadAerobicHighAvg: number | null;
	loadAerobicLowAvg: number | null;
	stressAvg: number | null;
	hrvLastNightMsAvg: number | null;
}

export interface BodyGoalDto {
	date: string;
	lastReadingDate: string | null;
	windowDays: number;
	targets: TargetSettings;
	weightTrendKg: number | null;
	weightRateKgPerWeek: number | null;
	bandPosition: WeightBandPosition;
	bandDistanceKg: number | null;
	bandEta: string | null;
	fatFreeTrendKg: number | null;
	fatFreeRateKgPerWeek: number | null;
	floorMarginKg: number | null;
	leanShare: number | null;
	leanStatus: LeanMassStatus;
}

export interface BodyLastDto {
	kind: FitIndexKind;
	date: string | null;
}

export interface BodyMeasurementDto {
	kind: FitIndexKind;
	measuredLocal: string;
	seq: number;
	date: string;
	weightKg: number | null;
	bmi: number | null;
	bodyFatPercent: number | null;
	fatFreeKg: number | null;
	subcutaneousFatPercent: number | null;
	visceralFat: number | null;
	bodyWaterPercent: number | null;
	skeletalMusclePercent: number | null;
	muscleMassKg: number | null;
	boneMassKg: number | null;
	proteinPercent: number | null;
	bmrKcal: number | null;
	metabolicAge: number | null;
	neckCm: number | null;
	shoulderCm: number | null;
	chestCm: number | null;
	waistCm: number | null;
	abdomenCm: number | null;
	hipCm: number | null;
	bicepsLeftCm: number | null;
	bicepsRightCm: number | null;
	thighLeftCm: number | null;
	thighRightCm: number | null;
	calfLeftCm: number | null;
	calfRightCm: number | null;
	waistHipRatio: number | null;
	weightTrendKg: number | null;
}

export interface HypothesesResponse {
	weeks: number;
	firstWeek: string | null;
	lastWeek: string | null;
	familySize: number;
	tests: HypothesisDto[];
}

export interface HypothesisDto {
	key: string;
	predictor: HypothesisSeries;
	outcome: HypothesisSeries;
	lagWeeks: number;
	n: number;
	effectiveN: number;
	windowStart: string | null;
	windowEnd: string | null;
	pearsonR: number | null;
	coefficient: number | null;
	standardError: number | null;
	tStatistic: number | null;
	pRaw: number | null;
	rSquared: number | null;
	failure: HypothesisFitFailure;
	pAdjusted: number | null;
	verdict: HypothesisVerdict;
	signAsExpected: boolean | null;
}
