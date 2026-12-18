# Assessment plans and final learning outcome results

Accepted on 18 December 2026.

## Context

The number of assessments already created cannot tell us whether a course has finished grading. Separate entry points also allowed a single mark to bypass checks on the student's overall results.

## Decision

Course creation requires a positive integer `expectedAssessmentCount`. The Excel column is `NumberOfAssessments`. Each offering copies its course default at creation. Changing the default affects future offerings. A college Admin can correct an offering's count before final retake results exist, subject to the number of assessments already created.

Evaluate each student separately. All planned assessments must exist. Each attended assessment requires all applicable marks. An explicit absence completes attendance processing and displays as N/A. Exclude the entire absent assessment from both sums and all outcome checks. For example, 24/30, N/A out of 20 and 36/50 yield 60/80 or 75%. All absent yields N/A. An attended zero counts and a missing mark remains pending.

At least 50% of original available marks is required for LO retake eligibility. The course passes when this threshold and all applicable outcome thresholds of 50% are met. LO Results is the only retake entry point. College Admins and assigned Tutors can correct a numeric final result even after a passing mark. LOTA does not schedule or count attempts. Original assessment totals are preserved. Final marks determine outcome status.

## Consequences

Existing offerings start with their current number of assessments, with a minimum of one. Each course inherits the largest existing count or one. Review these estimates for partially configured offerings. Rolling back the migration removes the two counts and leaves marks intact.

An absence can retain previously saved marks for attendance correction. Result calculations ignore them while absent. A final retake locks original marks and attendance for that student's affected assessment. Correcting the final result overwrites the current retake value without creating an attempt history.
