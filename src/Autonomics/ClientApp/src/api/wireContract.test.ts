import { describe, expect, it } from "vitest";

import {
	ACTIVITY_KINDS,
	DAY_TAGS,
	DEPENDENCY_STATUSES,
	DIGEST_TOPICS,
	FITINDEX_KINDS,
	GARMIN_CONNECTION_STATUSES,
	HR_ZONE_METHODS,
	HYPOTHESIS_FIT_FAILURES,
	HYPOTHESIS_SERIES,
	HYPOTHESIS_VERDICTS,
	LEAN_MASS_STATUSES,
	REPROCESS_SCOPES,
	RUN_COMPARISON_BASES,
	RUN_COMPARISON_VERDICTS,
	STRENGTH_ADVICE_VERDICTS,
	SYNC_RUN_STATUSES,
	SYNC_TRIGGERS,
	THROTTLE_CONDITIONS,
	THROTTLE_VERDICTS,
	TRAINING_WEEK_TYPES,
	VO2_PHASE_KINDS,
	WEEKLY_REVIEW_METRICS,
	WEIGHT_BAND_POSITIONS,
	WORKOUT_TYPES,
	type ActivitiesResponse,
	type ActivityDetailDto,
	type ActivityDto,
	type ActivityExerciseDto,
	type ActivityKind,
	type ActivityStrengthExerciseDto,
	type ActivityStrengthSetDto,
	type ActivityZoneDto,
	type DayTag,
	type DayTagsDto,
	type DayTagsRequest,
	type DependencyStatus,
	type DigestObservationDto,
	type DigestTopic,
	type FitIndexKind,
	type FitIndexUploadResponse,
	type GarminAuthStatusResponse,
	type GarminConnectionStatus,
	type GarminLoginRequest,
	type GarminLoginResponse,
	type GarminMfaRequest,
	type HrZoneMethod,
	type HrZoneProfileDto,
	type HypothesesResponse,
	type HypothesisDto,
	type HypothesisFitFailure,
	type HypothesisSeries,
	type HypothesisVerdict,
	type LeanMassStatus,
	type NewHrZoneProfile,
	type ReprocessRequest,
	type ReprocessResponse,
	type ReprocessScope,
	type RunClassificationRule,
	type RunClassificationSettings,
	type RunComparisonBasis,
	type RunComparisonDeltaDto,
	type RunComparisonSessionDto,
	type RunComparisonsResponse,
	type RunComparisonVerdict,
	type RunRouteRule,
	type RunWorkoutGroupDto,
	type SettingsDto,
	type SummaryResponse,
	type StatusResponse,
	type StrengthAdviceDto,
	type StrengthAdviceSetDto,
	type StrengthAdviceVerdict,
	type StrengthCellDto,
	type StrengthExerciseDto,
	type StrengthExerciseSetting,
	type StrengthResponse,
	type StrengthRoutineDto,
	type StrengthSessionDto,
	type StrengthSettings,
	type SyncBackfillRequest,
	type SyncFailedEndpointDto,
	type SyncFailedStepDto,
	type SyncRunDto,
	type SyncRunStatus,
	type SyncTrigger,
	type TargetSettings,
	type ThrottleCondition,
	type ThrottleDayDto,
	type ThrottleHrvFallingDto,
	type ThrottleSettings,
	type ThrottleShortSleepDto,
	type ThrottleSignalDto,
	type ThrottleVerdict,
	type TrainingBlockSetting,
	type TrainingCalendarDayDto,
	type TrainingCalendarSettings,
	type TrainingWeekType,
	type Vo2PhaseKind,
	type WeightBandPosition,
	type WorkoutType,
	type BodyGoalDto,
	type BodyLastDto,
	type BodyMeasurementDto,
	type DailyWellnessDto,
	type Vo2PhaseDto,
	type Vo2TrendDayDto,
	type Vo2TrendDto,
	type WellnessResponse,
	type Vo2RangeDto,
	type WeeklyAdherenceDto,
	type WeeklyBodyDto,
	type WeeklyReviewDto,
	type WeeklyReviewMetric,
	type WeeklyReviewMetricDto,
	type WeeklyResponse,
	type WeeklyRollupDto,
	type WeeklyTrainingDto,
	type WeeklyWellnessDto,
	type WorkoutTypeOverrideRequest,
} from "./types";
import wireContract from "./wireContract.json";

// The wire type string of a TypeScript field; a field whose type is not listed here cannot be described and fails tsc.
// The interface branches match structurally, so each interface must keep a property no other one has (or none of its
// siblings may be assignable to it).
type BaseWireType<T> = [T] extends [readonly (infer U)[]]
	? `${BaseWireType<U>}[]`
	: [T] extends [ActivityKind]
		? "ActivityKind"
		: [T] extends [HypothesisDto]
			? "HypothesisDto"
			: [T] extends [HypothesesResponse]
				? "HypothesesResponse"
				: [T] extends [HypothesisSeries]
					? "HypothesisSeries"
					: [T] extends [HypothesisVerdict]
						? "HypothesisVerdict"
						: [T] extends [HypothesisFitFailure]
							? "HypothesisFitFailure"
							: [T] extends [DayTag]
								? "DayTag"
								: [T] extends [ActivityDto]
									? "ActivityDto"
									: [T] extends [ActivityExerciseDto]
										? "ActivityExerciseDto"
										: [T] extends [ActivitiesResponse]
											? "ActivitiesResponse"
											: [T] extends [Vo2PhaseKind]
												? "Vo2PhaseKind"
												: [T] extends [BodyMeasurementDto]
													? "BodyMeasurementDto"
													: [T] extends [DailyWellnessDto]
														? "DailyWellnessDto"
														: [T] extends [Vo2PhaseDto]
															? "Vo2PhaseDto"
															: [T] extends [Vo2TrendDayDto]
																? "Vo2TrendDayDto"
																: [T] extends [Vo2TrendDto]
																	? "Vo2TrendDto"
																	: [T] extends [DependencyStatus]
																		? "DependencyStatus"
																		: [T] extends [DigestTopic]
																			? "DigestTopic"
																			: [T] extends [FitIndexKind]
																				? "FitIndexKind"
																				: [T] extends [GarminConnectionStatus]
																					? "GarminConnectionStatus"
																					: [T] extends [HrZoneMethod]
																						? "HrZoneMethod"
																						: [T] extends [ReprocessScope]
																							? "ReprocessScope"
																							: [T] extends [RunComparisonBasis]
																								? "RunComparisonBasis"
																								: [T] extends [RunComparisonVerdict]
																									? "RunComparisonVerdict"
																									: [T] extends [SyncRunStatus]
																										? "SyncRunStatus"
																										: [T] extends [SyncTrigger]
																											? "SyncTrigger"
																											: [T] extends [ThrottleCondition]
																												? "ThrottleCondition"
																												: [T] extends [ThrottleVerdict]
																													? "ThrottleVerdict"
																													: [T] extends [WorkoutType]
																														? "WorkoutType"
																														: [T] extends [LeanMassStatus]
																															? "LeanMassStatus"
																															: [T] extends [WeightBandPosition]
																																? "WeightBandPosition"
																																: [T] extends [WeeklyReviewMetric]
																																	? "WeeklyReviewMetric"
																																	: [T] extends [StrengthAdviceVerdict]
																																		? "StrengthAdviceVerdict"
																																		: [T] extends [TrainingWeekType]
																																			? "TrainingWeekType"
																																			: [T] extends [TrainingBlockSetting]
																																				? "TrainingBlockSetting"
																																				: [T] extends [TrainingCalendarDayDto]
																																					? "TrainingCalendarDayDto"
																																					: [T] extends [TrainingCalendarSettings]
																																						? "TrainingCalendarSettings"
																																						: [T] extends [string]
																																							? "string"
																																							: [T] extends [number]
																																								? "number"
																																								: [T] extends [boolean]
																																									? "boolean"
																																									: [T] extends [ThrottleSettings]
																																										? "ThrottleSettings"
																																										: [T] extends [RunClassificationSettings]
																																											? "RunClassificationSettings"
																																											: [T] extends [TargetSettings]
																																												? "TargetSettings"
																																												: [T] extends [BodyGoalDto]
																																													? "BodyGoalDto"
																																													: [T] extends [RunClassificationRule]
																																														? "RunClassificationRule"
																																														: [T] extends [RunRouteRule]
																																															? "RunRouteRule"
																																															: [T] extends [Vo2RangeDto]
																																																? "Vo2RangeDto"
																																																: [T] extends [WeeklyWellnessDto]
																																																	? "WeeklyWellnessDto"
																																																	: [T] extends [WeeklyTrainingDto]
																																																		? "WeeklyTrainingDto"
																																																		: [T] extends [WeeklyAdherenceDto]
																																																			? "WeeklyAdherenceDto"
																																																			: [T] extends [WeeklyBodyDto]
																																																				? "WeeklyBodyDto"
																																																				: [T] extends [WeeklyRollupDto]
																																																					? "WeeklyRollupDto"
																																																					: [T] extends [
																																																								DigestObservationDto,
																																																						  ]
																																																						? "DigestObservationDto"
																																																						: [T] extends [
																																																									WeeklyReviewDto,
																																																							  ]
																																																							? "WeeklyReviewDto"
																																																							: [T] extends [
																																																										WeeklyReviewMetricDto,
																																																								  ]
																																																								? "WeeklyReviewMetricDto"
																																																								: [T] extends [
																																																											RunComparisonSessionDto,
																																																									  ]
																																																									? "RunComparisonSessionDto"
																																																									: [
																																																												T,
																																																										  ] extends [
																																																												RunComparisonDeltaDto,
																																																										  ]
																																																										? "RunComparisonDeltaDto"
																																																										: [
																																																													T,
																																																											  ] extends [
																																																													RunWorkoutGroupDto,
																																																											  ]
																																																											? "RunWorkoutGroupDto"
																																																											: [
																																																														T,
																																																												  ] extends [
																																																														StrengthSessionDto,
																																																												  ]
																																																												? "StrengthSessionDto"
																																																												: [
																																																															T,
																																																													  ] extends [
																																																															StrengthCellDto,
																																																													  ]
																																																													? "StrengthCellDto"
																																																													: [
																																																																T,
																																																														  ] extends [
																																																																StrengthExerciseDto,
																																																														  ]
																																																														? "StrengthExerciseDto"
																																																														: [
																																																																	T,
																																																															  ] extends [
																																																																	StrengthRoutineDto,
																																																															  ]
																																																															? "StrengthRoutineDto"
																																																															: [
																																																																		T,
																																																																  ] extends [
																																																																		ThrottleSignalDto,
																																																																  ]
																																																																? "ThrottleSignalDto"
																																																																: [
																																																																			T,
																																																																	  ] extends [
																																																																			ThrottleShortSleepDto,
																																																																	  ]
																																																																	? "ThrottleShortSleepDto"
																																																																	: [
																																																																				T,
																																																																		  ] extends [
																																																																				ThrottleDayDto,
																																																																		  ]
																																																																		? "ThrottleDayDto"
																																																																		: [
																																																																					T,
																																																																			  ] extends [
																																																																					ThrottleHrvFallingDto,
																																																																			  ]
																																																																			? "ThrottleHrvFallingDto"
																																																																			: [
																																																																						T,
																																																																				  ] extends [
																																																																						SyncFailedEndpointDto,
																																																																				  ]
																																																																				? "SyncFailedEndpointDto"
																																																																				: [
																																																																							T,
																																																																					  ] extends [
																																																																							DayTagsDto,
																																																																					  ]
																																																																					? "DayTagsDto"
																																																																					: [
																																																																								T,
																																																																						  ] extends [
																																																																								DayTagsRequest,
																																																																						  ]
																																																																						? "DayTagsRequest"
																																																																						: [
																																																																									T,
																																																																							  ] extends [
																																																																									HrZoneProfileDto,
																																																																							  ]
																																																																							? "HrZoneProfileDto"
																																																																							: [
																																																																										T,
																																																																								  ] extends [
																																																																										ActivityDetailDto,
																																																																								  ]
																																																																								? "ActivityDetailDto"
																																																																								: [
																																																																											T,
																																																																									  ] extends [
																																																																											ActivityZoneDto,
																																																																									  ]
																																																																									? "ActivityZoneDto"
																																																																									: [
																																																																												T,
																																																																										  ] extends [
																																																																												ActivityStrengthExerciseDto,
																																																																										  ]
																																																																										? "ActivityStrengthExerciseDto"
																																																																										: [
																																																																													T,
																																																																											  ] extends [
																																																																													ActivityStrengthSetDto,
																																																																											  ]
																																																																											? "ActivityStrengthSetDto"
																																																																											: [
																																																																														T,
																																																																												  ] extends [
																																																																														SyncFailedStepDto,
																																																																												  ]
																																																																												? "SyncFailedStepDto"
																																																																												: [
																																																																															T,
																																																																													  ] extends [
																																																																															StrengthAdviceSetDto,
																																																																													  ]
																																																																													? "StrengthAdviceSetDto"
																																																																													: [
																																																																																T,
																																																																														  ] extends [
																																																																																StrengthAdviceDto,
																																																																														  ]
																																																																														? "StrengthAdviceDto"
																																																																														: [
																																																																																	T,
																																																																															  ] extends [
																																																																																	StrengthExerciseSetting,
																																																																															  ]
																																																																															? "StrengthExerciseSetting"
																																																																															: [
																																																																																		T,
																																																																																  ] extends [
																																																																																		StrengthSettings,
																																																																																  ]
																																																																																? "StrengthSettings"
																																																																																: never;

type WireType<T> = null extends T ? `${BaseWireType<Exclude<T, null>>} | null` : BaseWireType<T>;

type Descriptor<T> = { [K in keyof T]-?: WireType<T[K]> };

const TS_ENUMS: Record<keyof typeof wireContract.enums, readonly string[]> = {
	ActivityKind: ACTIVITY_KINDS,
	DayTag: DAY_TAGS,
	DependencyStatus: DEPENDENCY_STATUSES,
	DigestTopic: DIGEST_TOPICS,
	FitIndexKind: FITINDEX_KINDS,
	GarminConnectionStatus: GARMIN_CONNECTION_STATUSES,
	HrZoneMethod: HR_ZONE_METHODS,
	HypothesisFitFailure: HYPOTHESIS_FIT_FAILURES,
	HypothesisSeries: HYPOTHESIS_SERIES,
	HypothesisVerdict: HYPOTHESIS_VERDICTS,
	LeanMassStatus: LEAN_MASS_STATUSES,
	ReprocessScope: REPROCESS_SCOPES,
	RunComparisonBasis: RUN_COMPARISON_BASES,
	RunComparisonVerdict: RUN_COMPARISON_VERDICTS,
	StrengthAdviceVerdict: STRENGTH_ADVICE_VERDICTS,
	SyncRunStatus: SYNC_RUN_STATUSES,
	SyncTrigger: SYNC_TRIGGERS,
	ThrottleCondition: THROTTLE_CONDITIONS,
	ThrottleVerdict: THROTTLE_VERDICTS,
	TrainingWeekType: TRAINING_WEEK_TYPES,
	Vo2PhaseKind: VO2_PHASE_KINDS,
	WeeklyReviewMetric: WEEKLY_REVIEW_METRICS,
	WeightBandPosition: WEIGHT_BAND_POSITIONS,
	WorkoutType: WORKOUT_TYPES,
};

const statusResponse: Descriptor<StatusResponse> = {
	application: "string",
	version: "string",
	commit: "string | null",
	environment: "string",
	serverTimeUtc: "string",
	database: "DependencyStatus",
	blobDatabase: "DependencyStatus",
	timeZone: "string",
	today: "string",
	nextScheduledSyncAt: "string",
};

const garminAuthStatusResponse: Descriptor<GarminAuthStatusResponse> = {
	status: "GarminConnectionStatus",
	updatedAt: "string | null",
	lastError: "string | null",
};

const garminLoginRequest: Descriptor<GarminLoginRequest> = {
	password: "string",
};

const garminLoginResponse: Descriptor<GarminLoginResponse> = {
	status: "GarminConnectionStatus",
	challengeId: "string | null",
	challengeExpiresAt: "string | null",
};

const garminMfaRequest: Descriptor<GarminMfaRequest> = {
	challengeId: "string",
	code: "string",
};

const syncRunDto: Descriptor<SyncRunDto> = {
	id: "number",
	trigger: "SyncTrigger",
	status: "SyncRunStatus",
	startedAt: "string",
	finishedAt: "string | null",
	dailyUpserts: "number",
	activitiesAdded: "number",
	error: "string | null",
	windowFrom: "string | null",
	windowTo: "string | null",
	resumeFrom: "string | null",
	failures: "number",
	failedEndpoints: "SyncFailedEndpointDto[]",
	failedSteps: "SyncFailedStepDto[]",
	coolDownUntil: "string | null",
};

const syncFailedEndpointDto: Descriptor<SyncFailedEndpointDto> = { section: "string", name: "string", failed: "number" };
const syncFailedStepDto: Descriptor<SyncFailedStepDto> = { endpoint: "string", day: "string | null", kind: "string", status: "number | null" };

const throttleSettings: Descriptor<ThrottleSettings> = {
	minimumSignals: "number",
	baselineDays: "number",
	baselineGapDays: "number",
	baselineExcludedTags: "DayTag[]",
	minimumBaselineDays: "number",
	hrvAverageDays: "number",
	hrvSdMultiplier: "number",
	hrvStatusDays: "number",
	hrvStatusMinimumDays: "number",
	sleepAverageDays: "number",
	sleepFloorPercentile: "number",
	readinessAverageDays: "number",
	readinessFloorPercentile: "number",
	shortSleepHours: "number",
	shortSleepNights: "number",
	hrvFallingDays: "number",
	hrvFallingSdMultiplier: "number",
	hrvIntervalsFloorMs: "number | null",
};

const throttleShortSleepDto: Descriptor<ThrottleShortSleepDto> = {
	verdict: "ThrottleVerdict",
	shortestSleepS: "number | null",
	nightsInWindow: "number",
};

const throttleHrvFallingDto: Descriptor<ThrottleHrvFallingDto> = {
	verdict: "ThrottleVerdict",
	previousValue: "number | null",
	dropThreshold: "number | null",
	lastNightMs: "number | null",
};

const throttleSignalDto: Descriptor<ThrottleSignalDto> = {
	verdict: "ThrottleVerdict",
	value: "number | null",
	baseline: "number | null",
	threshold: "number | null",
	baselineCount: "number",
	previousValue: "number | null",
	lowStatusDays: "number | null",
};

const throttleDayDto: Descriptor<ThrottleDayDto> = {
	date: "string",
	condition: "ThrottleCondition",
	directive: "string | null",
	hrv: "ThrottleSignalDto",
	sleep: "ThrottleSignalDto",
	readiness: "ThrottleSignalDto",
	shortSleep: "ThrottleShortSleepDto",
	hrvFalling: "ThrottleHrvFallingDto",
	latestOvernightDate: "string | null",
	trainingCalendar: "TrainingCalendarDayDto | null",
};

const trainingBlockSetting: Descriptor<TrainingBlockSetting> = {
	name: "string",
	startDate: "string",
	endDate: "string",
	retestDate: "string | null",
	waveWeeks: "TrainingWeekType[] | null",
};

const trainingCalendarDayDto: Descriptor<TrainingCalendarDayDto> = {
	blockName: "string",
	weekNumber: "number",
	weekType: "TrainingWeekType",
	retestDate: "string | null",
	daysUntilRetest: "number | null",
};

const trainingCalendarSettings: Descriptor<TrainingCalendarSettings> = {
	blocks: "TrainingBlockSetting[]",
};

const runClassificationRule: Descriptor<RunClassificationRule> = {
	name: "string",
	workoutType: "WorkoutType",
	typeKeys: "string[]",
	minDistanceM: "number | null",
	maxDistanceM: "number | null",
	minDurationS: "number | null",
	maxDurationS: "number | null",
	minElevationGainMPerKm: "number | null",
	maxElevationGainMPerKm: "number | null",
	zone: "number | null",
	minZoneS: "number | null",
	structuredWorkout: "boolean | null",
	namePattern: "string | null",
};

const runRouteRule: Descriptor<RunRouteRule> = {
	name: "string",
	namePattern: "string | null",
	minElevationGainM: "number | null",
	maxElevationGainM: "number | null",
};

const runClassificationSettings: Descriptor<RunClassificationSettings> = {
	cadenceLockHrBpm: "number",
	cadenceLockPaceSPerKm: "number",
	z2MaxAvgHrBpm: "number",
	z2MaxZ4Min: "number",
	rules: "RunClassificationRule[]",
	routes: "RunRouteRule[]",
};

const targetSettings: Descriptor<TargetSettings> = {
	weightMinKg: "number | null",
	weightMaxKg: "number | null",
	leanMassFloorKg: "number | null",
	plannedQualityRunsPerWeek: "number",
	plannedLongRunsPerWeek: "number",
	plannedStrengthSessionsMin: "number",
	plannedStrengthSessionsPerWeek: "number",
};

const strengthExerciseSetting: Descriptor<StrengthExerciseSetting> = {
	exercise: "string",
	minReps: "number",
	maxReps: "number",
	incrementKg: "number | null",
};

const strengthSettings: Descriptor<StrengthSettings> = {
	exercises: "StrengthExerciseSetting[]",
};

const settingsDto: Descriptor<SettingsDto> = {
	throttle: "ThrottleSettings",
	runClassification: "RunClassificationSettings",
	targets: "TargetSettings",
	strength: "StrengthSettings",
	trainingCalendar: "TrainingCalendarSettings",
	updatedAt: "string | null",
};

const hrZoneProfileDto: Descriptor<HrZoneProfileDto> = {
	id: "number",
	validFrom: "string",
	method: "HrZoneMethod",
	maxHrBpm: "number",
	restingHrBpm: "number",
	z1Floor: "number",
	z2Floor: "number",
	z3Floor: "number",
	z4Floor: "number",
	z5Floor: "number",
	note: "string | null",
};

const newHrZoneProfile: Descriptor<NewHrZoneProfile> = {
	validFrom: "string",
	method: "HrZoneMethod",
	maxHrBpm: "number",
	restingHrBpm: "number",
	z1Floor: "number | null",
	z2Floor: "number | null",
	z3Floor: "number | null",
	z4Floor: "number | null",
	z5Floor: "number | null",
	note: "string | null",
};

const reprocessRequest: Descriptor<ReprocessRequest> = {
	from: "string | null",
	to: "string | null",
	scope: "ReprocessScope | null",
};

const syncBackfillRequest: Descriptor<SyncBackfillRequest> = {
	from: "string",
};

const reprocessResponse: Descriptor<ReprocessResponse> = {
	from: "string | null",
	to: "string | null",
	dailyWellnessRows: "number | null",
	bodyMeasurementRows: "number | null",
	activityRows: "number | null",
};

const fitIndexUploadResponse: Descriptor<FitIndexUploadResponse> = {
	uploadId: "number",
	kind: "FitIndexKind",
	filename: "string",
	sha256: "string",
	alreadyStored: "boolean",
	readings: "number",
	bodyMeasurementRows: "number",
};

const vo2RangeDto: Descriptor<Vo2RangeDto> = {
	first: "number | null",
	firstDate: "string | null",
	latest: "number | null",
	latestDate: "string | null",
	change: "number | null",
};

const summaryResponse: Descriptor<SummaryResponse> = {
	from: "string",
	to: "string",
	days: "number",
	daysWithData: "number",
	vo2Max: "Vo2RangeDto",
	hrvLastNightMsAvg: "number | null",
	restingHrBpmAvg: "number | null",
	sleepScoreAvg: "number | null",
	readinessScoreAvg: "number | null",
	stressAvg: "number | null",
	runSessions: "number",
	runDistanceKm: "number",
	runTimeS: "number",
	strengthSessions: "number",
	swimSessions: "number",
	totalLoad: "number",
	trainingCalendar: "TrainingCalendarDayDto | null",
};

const weeklyWellnessDto: Descriptor<WeeklyWellnessDto> = {
	restingHrBpm: "number | null",
	hrvLastNightMs: "number | null",
	stressAvg: "number | null",
	sleepScore: "number | null",
	readinessScore: "number | null",
	bodyBatteryCharged: "number | null",
	bodyBatteryDrained: "number | null",
	loadAerobicLow: "number | null",
	loadAerobicHigh: "number | null",
	loadAnaerobic: "number | null",
	steps: "number | null",
	activeKcal: "number | null",
	vigorousMinutes: "number | null",
	sleepS: "number | null",
	vo2Max: "number | null",
};

const weeklyTrainingDto: Descriptor<WeeklyTrainingDto> = {
	runSessions: "number",
	runDistanceKm: "number",
	runTimeS: "number",
	strengthSessions: "number",
	swimSessions: "number",
	swimDistanceM: "number",
	totalLoad: "number",
};

const weeklyBodyDto: Descriptor<WeeklyBodyDto> = {
	weightKg: "number | null",
	bmi: "number | null",
	bodyFatPercent: "number | null",
	fatFreeKg: "number | null",
	subcutaneousFatPercent: "number | null",
	visceralFat: "number | null",
	bodyWaterPercent: "number | null",
	skeletalMusclePercent: "number | null",
	muscleMassKg: "number | null",
	boneMassKg: "number | null",
	proteinPercent: "number | null",
	bmrKcal: "number | null",
	metabolicAge: "number | null",
	neckCm: "number | null",
	shoulderCm: "number | null",
	chestCm: "number | null",
	waistCm: "number | null",
	abdomenCm: "number | null",
	hipCm: "number | null",
	bicepsLeftCm: "number | null",
	bicepsRightCm: "number | null",
	thighLeftCm: "number | null",
	thighRightCm: "number | null",
	calfLeftCm: "number | null",
	calfRightCm: "number | null",
	waistHipRatio: "number | null",
};

const weeklyAdherenceDto: Descriptor<WeeklyAdherenceDto> = {
	qualityRuns: "number",
	plannedQualityRuns: "number",
	longRuns: "number",
	compliantLongRuns: "number",
	plannedLongRuns: "number",
	strengthSessions: "number",
	plannedStrengthMin: "number",
	plannedStrengthSessions: "number",
	slotsMet: "number",
	slotsTotal: "number",
};

const weeklyRollupDto: Descriptor<WeeklyRollupDto> = {
	weekStart: "string",
	from: "string",
	to: "string",
	days: "number",
	daysWithData: "number",
	wellness: "WeeklyWellnessDto",
	training: "WeeklyTrainingDto",
	adherence: "WeeklyAdherenceDto | null",
	body: "WeeklyBodyDto",
};

const weeklyResponse: Descriptor<WeeklyResponse> = {
	from: "string",
	to: "string",
	weeks: "WeeklyRollupDto[]",
	digestWeekStart: "string | null",
	digest: "DigestObservationDto[]",
	review: "WeeklyReviewDto | null",
};

const weeklyReviewDto: Descriptor<WeeklyReviewDto> = {
	weekStart: "string",
	baselineWeeks: "number",
	metrics: "WeeklyReviewMetricDto[]",
};

const weeklyReviewMetricDto: Descriptor<WeeklyReviewMetricDto> = {
	metric: "WeeklyReviewMetric",
	value: "number | null",
	change: "number | null",
	mean: "number | null",
};

const digestObservationDto: Descriptor<DigestObservationDto> = {
	topic: "DigestTopic",
	text: "string",
	value: "number",
	baseline: "number",
};

const runComparisonSessionDto: Descriptor<RunComparisonSessionDto> = {
	activityId: "number",
	date: "string",
	typeKey: "string | null",
	workoutRule: "string | null",
	hrSource: "string",
	hrSourceFlagged: "boolean",
	distanceKm: "number | null",
	durationS: "number | null",
	avgPaceSPerKm: "number | null",
	fastest1kS: "number | null",
	fastest5kS: "number | null",
	avgHrBpm: "number | null",
	maxHrBpm: "number | null",
	z4Min: "number | null",
	avgRespiration: "number | null",
	avgPowerW: "number | null",
	wPerBpm: "number | null",
	decouplingPercent: "number | null",
	cadenceLockExcludedMin: "number | null",
	z2ComplianceFlag: "string | null",
	trainingLoad: "number | null",
};

const runComparisonDeltaDto: Descriptor<RunComparisonDeltaDto> = {
	windowSize: "number",
	firstFrom: "string",
	firstTo: "string",
	lastFrom: "string",
	lastTo: "string",
	avgPaceSPerKm: "number | null",
	fastest1kS: "number | null",
	fastest5kS: "number | null",
	avgHrBpm: "number | null",
	maxHrBpm: "number | null",
	z4Min: "number | null",
	avgRespiration: "number | null",
	avgPowerW: "number | null",
	wPerBpm: "number | null",
	trainingLoad: "number | null",
};

const runWorkoutGroupDto: Descriptor<RunWorkoutGroupDto> = {
	workoutType: "WorkoutType",
	route: "string | null",
	basis: "RunComparisonBasis",
	sessions: "RunComparisonSessionDto[]",
	deltas: "RunComparisonDeltaDto | null",
	verdict: "RunComparisonVerdict",
	verdictSummary: "string | null",
};

const runComparisonsResponse: Descriptor<RunComparisonsResponse> = {
	from: "string",
	to: "string",
	totalRuns: "number",
	groups: "RunWorkoutGroupDto[]",
};

const strengthSessionDto: Descriptor<StrengthSessionDto> = {
	activityId: "number",
	date: "string",
	durationS: "number | null",
	movingS: "number | null",
	sets: "number | null",
	reps: "number | null",
	tonnageKg: "number | null",
	avgHrBpm: "number | null",
	maxHrBpm: "number | null",
	anaerobicTe: "number | null",
	trainingLoad: "number | null",
};

const strengthCellDto: Descriptor<StrengthCellDto> = {
	activityId: "number",
	performed: "boolean",
	sets: "number | null",
	reps: "number | null",
	maxWeightKg: "number | null",
	volumeKg: "number | null",
	outlier: "boolean",
};

const strengthAdviceSetDto: Descriptor<StrengthAdviceSetDto> = {
	reps: "number",
	weightKg: "number | null",
};

const strengthAdviceDto: Descriptor<StrengthAdviceDto> = {
	verdict: "StrengthAdviceVerdict",
	minReps: "number",
	maxReps: "number",
	incrementKg: "number | null",
	suggestedWeightKg: "number | null",
	sessionActivityId: "number",
	sessionDate: "string",
	workingSets: "StrengthAdviceSetDto[]",
	warmupSetsIgnored: "number",
};

const strengthExerciseDto: Descriptor<StrengthExerciseDto> = {
	exercise: "string",
	cells: "StrengthCellDto[]",
	firstThirdKg: "number | null",
	lastThirdKg: "number | null",
	deltaKg: "number | null",
	advice: "StrengthAdviceDto | null",
};

const strengthRoutineDto: Descriptor<StrengthRoutineDto> = {
	routine: "string",
	sessions: "StrengthSessionDto[]",
	exercises: "StrengthExerciseDto[]",
};

const strengthResponse: Descriptor<StrengthResponse> = {
	from: "string",
	to: "string",
	sessions: "number",
	spanDays: "number",
	sessionsPerWeek: "number | null",
	plannedSessionsPerWeek: "number",
	plannedSessions: "number",
	compliancePercent: "number | null",
	totalTonnageKg: "number | null",
	setsPerWeek: "number | null",
	workMinutesPerWeek: "number | null",
	routines: "StrengthRoutineDto[]",
};

const activityExerciseDto: Descriptor<ActivityExerciseDto> = {
	exercise: "string",
	sets: "number | null",
	reps: "number | null",
	maxWeightKg: "number | null",
};

const activityDto: Descriptor<ActivityDto> = {
	activityId: "number",
	date: "string",
	startTimeLocal: "string",
	kind: "ActivityKind",
	typeKey: "string | null",
	workoutType: "string | null",
	distanceM: "number | null",
	durationS: "number | null",
	movingS: "number | null",
	avgPaceSPerKm: "number | null",
	elevationGainM: "number | null",
	avgHrBpm: "number | null",
	maxHrBpm: "number | null",
	avgPowerW: "number | null",
	avgRespiration: "number | null",
	aerobicTe: "number | null",
	anaerobicTe: "number | null",
	trainingLoad: "number | null",
	fastest1kS: "number | null",
	fastest5kS: "number | null",
	wPerBpm: "number | null",
	decouplingPercent: "number | null",
	hrSource: "string",
	z1Min: "number | null",
	z2Min: "number | null",
	z3Min: "number | null",
	z4Min: "number | null",
	z5Min: "number | null",
	sets: "number | null",
	reps: "number | null",
	tonnageKg: "number | null",
	exercises: "ActivityExerciseDto[]",
};

const activitiesResponse: Descriptor<ActivitiesResponse> = {
	from: "string",
	to: "string",
	activities: "ActivityDto[]",
};

const activityDetailDto: Descriptor<ActivityDetailDto> = {
	activity: "ActivityDto",
	workoutRule: "string | null",
	workoutTypeOverridden: "boolean",
	zoneProfile: "HrZoneProfileDto | null",
	zones: "ActivityZoneDto[]",
	strengthExercises: "ActivityStrengthExerciseDto[] | null",
};

const workoutTypeOverrideRequest: Descriptor<WorkoutTypeOverrideRequest> = {
	workoutType: "WorkoutType | null",
};

const activityZoneDto: Descriptor<ActivityZoneDto> = {
	zone: "number",
	floorBpm: "number",
	ceilingBpm: "number | null",
	minutes: "number",
	percent: "number | null",
};

const activityStrengthExerciseDto: Descriptor<ActivityStrengthExerciseDto> = {
	exercise: "string",
	sets: "ActivityStrengthSetDto[]",
};

const activityStrengthSetDto: Descriptor<ActivityStrengthSetDto> = {
	setNumber: "number",
	reps: "number | null",
	weightKg: "number | null",
	durationS: "number | null",
	topSet: "boolean",
};

const bodyGoalDto: Descriptor<BodyGoalDto> = {
	date: "string",
	lastReadingDate: "string | null",
	windowDays: "number",
	targets: "TargetSettings",
	weightTrendKg: "number | null",
	weightRateKgPerWeek: "number | null",
	bandPosition: "WeightBandPosition",
	bandDistanceKg: "number | null",
	bandEta: "string | null",
	fatFreeTrendKg: "number | null",
	fatFreeRateKgPerWeek: "number | null",
	floorMarginKg: "number | null",
	leanShare: "number | null",
	leanStatus: "LeanMassStatus",
};

const bodyLastDto: Descriptor<BodyLastDto> = {
	kind: "FitIndexKind",
	date: "string | null",
};

const bodyMeasurementDto: Descriptor<BodyMeasurementDto> = {
	kind: "FitIndexKind",
	measuredLocal: "string",
	seq: "number",
	date: "string",
	weightKg: "number | null",
	bmi: "number | null",
	bodyFatPercent: "number | null",
	fatFreeKg: "number | null",
	subcutaneousFatPercent: "number | null",
	visceralFat: "number | null",
	bodyWaterPercent: "number | null",
	skeletalMusclePercent: "number | null",
	muscleMassKg: "number | null",
	boneMassKg: "number | null",
	proteinPercent: "number | null",
	bmrKcal: "number | null",
	metabolicAge: "number | null",
	neckCm: "number | null",
	shoulderCm: "number | null",
	chestCm: "number | null",
	waistCm: "number | null",
	abdomenCm: "number | null",
	hipCm: "number | null",
	bicepsLeftCm: "number | null",
	bicepsRightCm: "number | null",
	thighLeftCm: "number | null",
	thighRightCm: "number | null",
	calfLeftCm: "number | null",
	calfRightCm: "number | null",
	waistHipRatio: "number | null",
	weightTrendKg: "number | null",
};

const dailyWellnessDto: Descriptor<DailyWellnessDto> = {
	date: "string",
	bpSystolic: "number | null",
	bpDiastolic: "number | null",
	restingHrBpm: "number | null",
	maxHrBpm: "number | null",
	spo2AvgPercent: "number | null",
	spo2LowestPercent: "number | null",
	spo2SleepAvgPercent: "number | null",
	respirationWakingAvg: "number | null",
	respirationSleepAvg: "number | null",
	readinessScore: "number | null",
	recoveryTimeH: "number | null",
	hrvLastNightMs: "number | null",
	hrv7dAvgMs: "number | null",
	hrvStatus: "string | null",
	hrvBaselineLowUpperMs: "number | null",
	hrvBaselineBalancedLowMs: "number | null",
	hrvBaselineBalancedUpperMs: "number | null",
	sleepScore: "number | null",
	sleepS: "number | null",
	sleepDeepPercent: "number | null",
	sleepRemPercent: "number | null",
	sleepStressAvg: "number | null",
	stressAvg: "number | null",
	bodyBatteryCharged: "number | null",
	bodyBatteryDrained: "number | null",
	vo2Max: "number | null",
	fitnessAge: "number | null",
	heatAcclimationPercent: "number | null",
	altitudeAcclimationPercent: "number | null",
	loadAerobicLow: "number | null",
	loadAerobicHigh: "number | null",
	loadAnaerobic: "number | null",
	loadAerobicLowTargetMin: "number | null",
	loadAerobicLowTargetMax: "number | null",
	loadAerobicHighTargetMin: "number | null",
	loadAerobicHighTargetMax: "number | null",
	loadAnaerobicTargetMin: "number | null",
	loadAnaerobicTargetMax: "number | null",
	loadBalanceFeedback: "string | null",
	acwr: "number | null",
	acuteLoad: "number | null",
	chronicLoad: "number | null",
	acuteLoadOptimalMin: "number | null",
	acuteLoadOptimalMax: "number | null",
	acwrStatus: "string | null",
	trainingStatus: "number | null",
	fitnessTrend: "number | null",
	steps: "number | null",
	stepGoal: "number | null",
	vigorousMinutes: "number | null",
	activeKcal: "number | null",
	bmrKcal: "number | null",
	hydrationMl: "number | null",
	sweatLossMl: "number | null",
};

const vo2PhaseDto: Descriptor<Vo2PhaseDto> = {
	kind: "Vo2PhaseKind",
	start: "string",
	end: "string",
	days: "number",
	startMean: "number",
	endMean: "number",
	change: "number",
	loadAerobicHighAvg: "number | null",
	loadAerobicLowAvg: "number | null",
	stressAvg: "number | null",
	hrvLastNightMsAvg: "number | null",
};

const vo2TrendDayDto: Descriptor<Vo2TrendDayDto> = {
	date: "string",
	vo2Max: "number | null",
	rollingMean: "number",
	slope: "number",
};

const vo2TrendDto: Descriptor<Vo2TrendDto> = {
	days: "Vo2TrendDayDto[]",
	phases: "Vo2PhaseDto[]",
};

const wellnessResponse: Descriptor<WellnessResponse> = {
	from: "string",
	to: "string",
	metrics: "string[]",
	days: "DailyWellnessDto[]",
	vo2Trend: "Vo2TrendDto | null",
};

const dayTagsDto: Descriptor<DayTagsDto> = {
	date: "string",
	tags: "DayTag[]",
};

const dayTagsRequest: Descriptor<DayTagsRequest> = {
	tags: "DayTag[] | null",
};

const hypothesesResponse: Descriptor<HypothesesResponse> = {
	weeks: "number",
	firstWeek: "string | null",
	lastWeek: "string | null",
	familySize: "number",
	tests: "HypothesisDto[]",
};

const hypothesisDto: Descriptor<HypothesisDto> = {
	key: "string",
	predictor: "HypothesisSeries",
	outcome: "HypothesisSeries",
	lagWeeks: "number",
	n: "number",
	effectiveN: "number",
	windowStart: "string | null",
	windowEnd: "string | null",
	pearsonR: "number | null",
	coefficient: "number | null",
	standardError: "number | null",
	tStatistic: "number | null",
	pRaw: "number | null",
	rSquared: "number | null",
	failure: "HypothesisFitFailure",
	pAdjusted: "number | null",
	verdict: "HypothesisVerdict",
	signAsExpected: "boolean | null",
};

const TS_TYPES: Record<keyof typeof wireContract.types, Record<string, string>> = {
	BodyGoalDto: bodyGoalDto,
	BodyLastDto: bodyLastDto,
	BodyMeasurementDto: bodyMeasurementDto,
	DailyWellnessDto: dailyWellnessDto,
	DayTagsDto: dayTagsDto,
	DayTagsRequest: dayTagsRequest,
	FitIndexUploadResponse: fitIndexUploadResponse,
	GarminAuthStatusResponse: garminAuthStatusResponse,
	GarminLoginRequest: garminLoginRequest,
	GarminLoginResponse: garminLoginResponse,
	GarminMfaRequest: garminMfaRequest,
	HrZoneProfileDto: hrZoneProfileDto,
	NewHrZoneProfile: newHrZoneProfile,
	ReprocessRequest: reprocessRequest,
	ReprocessResponse: reprocessResponse,
	RunClassificationRule: runClassificationRule,
	RunClassificationSettings: runClassificationSettings,
	RunComparisonDeltaDto: runComparisonDeltaDto,
	RunComparisonSessionDto: runComparisonSessionDto,
	RunComparisonsResponse: runComparisonsResponse,
	RunRouteRule: runRouteRule,
	RunWorkoutGroupDto: runWorkoutGroupDto,
	SettingsDto: settingsDto,
	StatusResponse: statusResponse,
	StrengthAdviceDto: strengthAdviceDto,
	StrengthAdviceSetDto: strengthAdviceSetDto,
	StrengthCellDto: strengthCellDto,
	StrengthExerciseDto: strengthExerciseDto,
	StrengthExerciseSetting: strengthExerciseSetting,
	StrengthSettings: strengthSettings,
	ActivitiesResponse: activitiesResponse,
	ActivityDetailDto: activityDetailDto,
	ActivityDto: activityDto,
	ActivityExerciseDto: activityExerciseDto,
	ActivityStrengthExerciseDto: activityStrengthExerciseDto,
	ActivityStrengthSetDto: activityStrengthSetDto,
	ActivityZoneDto: activityZoneDto,
	StrengthResponse: strengthResponse,
	StrengthRoutineDto: strengthRoutineDto,
	StrengthSessionDto: strengthSessionDto,
	SummaryResponse: summaryResponse,
	SyncBackfillRequest: syncBackfillRequest,
	SyncFailedEndpointDto: syncFailedEndpointDto,
	SyncFailedStepDto: syncFailedStepDto,
	SyncRunDto: syncRunDto,
	TargetSettings: targetSettings,
	ThrottleDayDto: throttleDayDto,
	ThrottleHrvFallingDto: throttleHrvFallingDto,
	ThrottleSettings: throttleSettings,
	ThrottleShortSleepDto: throttleShortSleepDto,
	ThrottleSignalDto: throttleSignalDto,
	TrainingBlockSetting: trainingBlockSetting,
	TrainingCalendarDayDto: trainingCalendarDayDto,
	TrainingCalendarSettings: trainingCalendarSettings,
	Vo2PhaseDto: vo2PhaseDto,
	Vo2RangeDto: vo2RangeDto,
	Vo2TrendDayDto: vo2TrendDayDto,
	Vo2TrendDto: vo2TrendDto,
	WeeklyAdherenceDto: weeklyAdherenceDto,
	WeeklyBodyDto: weeklyBodyDto,
	WeeklyResponse: weeklyResponse,
	WeeklyReviewDto: weeklyReviewDto,
	WeeklyReviewMetricDto: weeklyReviewMetricDto,
	DigestObservationDto: digestObservationDto,
	WeeklyRollupDto: weeklyRollupDto,
	WeeklyTrainingDto: weeklyTrainingDto,
	WeeklyWellnessDto: weeklyWellnessDto,
	WellnessResponse: wellnessResponse,
	HypothesesResponse: hypothesesResponse,
	HypothesisDto: hypothesisDto,
	WorkoutTypeOverrideRequest: workoutTypeOverrideRequest,
};

describe("wire contract", () => {
	it.each(Object.entries(wireContract.enums))("lists the %s members exactly as the TypeScript array", (name, members) => {
		expect(TS_ENUMS[name as keyof typeof TS_ENUMS]).toEqual(members);
	});

	it.each(Object.entries(wireContract.types))("describes %s exactly as the TypeScript interface", (name, shape) => {
		expect(TS_TYPES[name as keyof typeof TS_TYPES]).toEqual(shape);
	});
});
