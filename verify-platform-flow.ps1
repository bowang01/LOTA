$ErrorActionPreference = 'Stop'
$envValues = @{}
Get-Content .env | Where-Object { $_ -match '^(ADMIN_EMAIL|ADMIN_PASSWORD|MSSQL_SA_PASSWORD)=' } | ForEach-Object { $p = $_ -split '=',2; $envValues[$p[0]] = $p[1] }
$base = 'http://localhost:3000'
$platform = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$testEmail = 'lota-test-' + [guid]::NewGuid().ToString('N') + '@example.invalid'
$testPassword = 'Temp_' + [guid]::NewGuid().ToString('N') + 'aA1!'
$testId = $null
$testCourseId = $null
$testTypeId = $null
$testQualificationId = $null
$testTrimesterId = $null
$testOfferingId = $null
$testEnrolmentId = $null
$testOutcomeId = $null
$testAssessmentTypeId = $null
$testAssessmentId = $null
$testTutorAssessmentId = $null
$collegeAdminId = $null
$collegeAdminEmail = 'lota-test-college-' + [guid]::NewGuid().ToString('N') + '@example.invalid'
$memberId = $null
$memberEmail = 'lota-test-member-' + [guid]::NewGuid().ToString('N') + '@example.invalid'
$otherCollegeId = $null
$otherCollegeAdminId = $null
$otherCollegeAdminEmail = 'lota-test-other-' + [guid]::NewGuid().ToString('N') + '@example.invalid'
$otherTypeId = $null
$otherQualificationId = $null
$otherCourseId = $null
function Req($method,$path,$session,$body,$token) {
    $session.Headers.Remove('X-CSRF-TOKEN')
    $args = @{ Uri = "$base$path"; Method = $method; WebSession = $session; UseBasicParsing = $true; ErrorAction = 'Stop' }
    if ($null -ne $body) { $args.ContentType = 'application/json'; $args.Body = $body | ConvertTo-Json -Compress -Depth 6 }
    if ($token) { $args.Headers = @{ 'X-CSRF-TOKEN' = $token } }
    try { return Invoke-WebRequest @args } catch { if ($_.Exception.Response) { return $_.Exception.Response }; throw }
}
function Check($name,$response,$status) { if ([int]$response.StatusCode -ne $status) { throw "$name expected $status got $([int]$response.StatusCode)" }; Write-Output "$name`: $status" }
try {
    $token = (Req GET '/api/auth/csrf' $platform $null $null).Content | ConvertFrom-Json
    Check 'Super administrator login' (Req POST '/api/auth/login' $platform @{ email=$envValues.ADMIN_EMAIL; password=$envValues.ADMIN_PASSWORD; rememberMe=$false } $token.token) 204
    $token = (Req GET '/api/auth/csrf' $platform $null $null).Content | ConvertFrom-Json
    $school = $platform
    $schoolToken = $token
    $collegeResponse = Req GET '/api/school/colleges' $school $null $null
    Check 'School college list' $collegeResponse 200
    $it = @($collegeResponse.Content | ConvertFrom-Json) | Where-Object { $_.code -eq 'IT' }
    if (-not $it) { throw 'IT college not found.' }
    $schoolToken = (Req GET '/api/auth/csrf' $school $null $null).Content | ConvertFrom-Json
    Check 'Super administrator cannot become college admin' (Req POST "/api/school/colleges/$($it.id)/administrators" $school @{ email=$envValues.ADMIN_EMAIL } $schoolToken.token) 409
    Check 'School admin denied college business' (Req GET '/api/admin/courses' $school $null $null) 403
    Check 'School admin denied college member API' (Req GET '/api/colleges' $school $null $null) 403
    $collegeId = [guid]::Empty
    if (-not [guid]::TryParse($it.id, [ref]$collegeId)) { throw 'Unexpected college id.' }
    $collegeAdminPassword = 'Temp_' + [guid]::NewGuid().ToString('N') + 'aA1!'
    $collegeAdmin = Req POST "/api/school/colleges/$collegeId/administrators/new" $school @{ email=$collegeAdminEmail; firstName='College'; lastName='Test'; temporaryPassword=$collegeAdminPassword } $schoolToken.token
    Check 'Create college administrator' $collegeAdmin 201
    $collegeAdminId = ($collegeAdmin.Content | ConvertFrom-Json).id
    $parsedAdminId = [guid]::Empty
    if (-not [guid]::TryParse($collegeAdminId, [ref]$parsedAdminId)) { $collegeAdminId = $null; throw 'Unexpected college admin id; manual cleanup required.' }
    $otherCode = 'T' + [guid]::NewGuid().ToString('N')
    $otherCollegeResult = Req POST '/api/school/colleges' $school @{ name='Temporary test college'; code=$otherCode } $schoolToken.token
    Check 'Create second test college' $otherCollegeResult 201
    $otherCollegeId = ($otherCollegeResult.Content | ConvertFrom-Json).id
    $parsedOtherCollegeId = [guid]::Empty
    if (-not [guid]::TryParse($otherCollegeId, [ref]$parsedOtherCollegeId)) { $otherCollegeId = $null; throw 'Unexpected college id; manual cleanup required.' }
    $otherPassword = 'Temp_' + [guid]::NewGuid().ToString('N') + 'aA1!'
    $otherAdminResult = Req POST "/api/school/colleges/$otherCollegeId/administrators/new" $school @{ email=$otherCollegeAdminEmail; firstName='Other'; lastName='Test'; temporaryPassword=$otherPassword } $schoolToken.token
    Check 'Create second college administrator' $otherAdminResult 201
    $otherCollegeAdminId = ($otherAdminResult.Content | ConvertFrom-Json).id
    $parsedOtherAdminId = [guid]::Empty
    if (-not [guid]::TryParse($otherCollegeAdminId, [ref]$parsedOtherAdminId)) { $otherCollegeAdminId = $null; throw 'Unexpected administrator id; manual cleanup required.' }
    $administrators = Req GET "/api/school/colleges/$otherCollegeId/administrators" $school $null $null
    Check 'School lists college administrators' $administrators 200
    if (-not (@($administrators.Content | ConvertFrom-Json) | Where-Object { $_.userId -eq $otherCollegeAdminId })) { throw 'New administrator missing from college list.' }
    Check 'Remove college administrator role' (Req DELETE "/api/school/colleges/$otherCollegeId/administrators/$otherCollegeAdminId" $school $null $schoolToken.token) 204
    Check 'Restore college administrator role' (Req POST "/api/school/colleges/$otherCollegeId/administrators" $school @{ email=$otherCollegeAdminEmail } $schoolToken.token) 204
    $other = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $otherToken = (Req GET '/api/auth/csrf' $other $null $null).Content | ConvertFrom-Json
    Check 'Second college administrator login' (Req POST '/api/auth/login' $other @{ email=$otherCollegeAdminEmail; password=$otherPassword; rememberMe=$false } $otherToken.token) 204
    $otherToken = (Req GET '/api/auth/csrf' $other $null $null).Content | ConvertFrom-Json
    $otherNewPassword = 'Updated_' + [guid]::NewGuid().ToString('N') + 'aA1!'
    Check 'Second college administrator changes password' (Req POST '/api/auth/change-password' $other @{ currentPassword=$otherPassword; newPassword=$otherNewPassword } $otherToken.token) 204
    Check 'Disable college' (Req PUT "/api/school/colleges/$otherCollegeId/status" $school @{ isActive=$false } $schoolToken.token) 204
    Check 'Disabled college denies member access' (Req GET "/api/colleges/$otherCollegeId/workspace/courses" $other $null $null) 403
    Check 'Re-enable college' (Req PUT "/api/school/colleges/$otherCollegeId/status" $school @{ isActive=$true } $schoolToken.token) 204
    Check 'Re-enabled college permits member access' (Req GET "/api/colleges/$otherCollegeId/workspace/courses" $other $null $null) 200
    $otherToken = (Req GET '/api/auth/csrf' $other $null $null).Content | ConvertFrom-Json
    Check 'Same account receives second college student role' (Req POST "/api/colleges/$otherCollegeId/workspace/members" $other @{ email=$collegeAdminEmail; role='Student' } $otherToken.token) 204
    $school = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $schoolToken = (Req GET '/api/auth/csrf' $school $null $null).Content | ConvertFrom-Json
    Check 'College admin login' (Req POST '/api/auth/login' $school @{ email=$collegeAdminEmail; password=$collegeAdminPassword; rememberMe=$false } $schoolToken.token) 204
    Check 'College admin password required' (Req GET "/api/colleges/$collegeId/workspace/courses" $school $null $null) 403
    $schoolToken = (Req GET '/api/auth/csrf' $school $null $null).Content | ConvertFrom-Json
    $collegeNewPassword = 'Updated_' + [guid]::NewGuid().ToString('N') + 'aA1!'
    Check 'College admin changes password' (Req POST '/api/auth/change-password' $school @{ currentPassword=$collegeAdminPassword; newPassword=$collegeNewPassword } $schoolToken.token) 204
    Check 'First college administrator has second college student access' (Req GET "/api/colleges/$otherCollegeId/student/results" $school $null $null) 200
    Check 'First college administrator denied second college admin access' (Req GET "/api/colleges/$otherCollegeId/workspace/courses" $school $null $null) 403
    Check 'Second college administrator denied first college admin access' (Req GET "/api/colleges/$collegeId/workspace/courses" $other $null $null) 403
    foreach ($module in @('courses', 'students', 'tutors', 'trimesters', 'qualifications')) {
        Check "College workspace $module" (Req GET "/api/colleges/$collegeId/workspace/$module" $school $null $null) 200
    }
    Check 'Other college workspace denied' (Req GET "/api/colleges/$([guid]::NewGuid())/workspace/courses" $school $null $null) 403
    $schoolToken = (Req GET '/api/auth/csrf' $school $null $null).Content | ConvertFrom-Json
    $memberPassword = 'Temp_' + [guid]::NewGuid().ToString('N') + 'aA1!'
    $memberResult = Req POST "/api/colleges/$collegeId/workspace/members/new" $school @{ email=$memberEmail; firstName='Member'; lastName='Test'; temporaryPassword=$memberPassword; role='Student' } $schoolToken.token
    Check 'Create student member' $memberResult 201
    $memberId = ($memberResult.Content | ConvertFrom-Json).id
    $parsedMemberId = [guid]::Empty
    if (-not [guid]::TryParse($memberId, [ref]$parsedMemberId)) { $memberId = $null; throw 'Unexpected member id; manual cleanup required.' }
    Check 'Assign second college role' (Req POST "/api/colleges/$collegeId/workspace/members" $school @{ email=$memberEmail; role='Tutor' } $schoolToken.token) 204
    Check 'College admin cannot assign Admin role' (Req POST "/api/colleges/$collegeId/workspace/members" $school @{ email=$memberEmail; role='Admin' } $schoolToken.token) 400
    Check 'Remove unused tutor role' (Req DELETE "/api/colleges/$collegeId/workspace/members/$memberId/roles/Tutor" $school $null $schoolToken.token) 204
    Check 'Reassign tutor role' (Req POST "/api/colleges/$collegeId/workspace/members" $school @{ email=$memberEmail; role='Tutor' } $schoolToken.token) 204
    $studentList = (Req GET "/api/colleges/$collegeId/workspace/students" $school $null $null).Content | ConvertFrom-Json
    $tutorList = (Req GET "/api/colleges/$collegeId/workspace/tutors" $school $null $null).Content | ConvertFrom-Json
    if (-not ($studentList | Where-Object { $_.id -eq $memberId }) -or -not ($tutorList | Where-Object { $_.id -eq $memberId })) { throw 'Multi-role member not visible in both lists.' }
    $typeName = 'Temp-' + [guid]::NewGuid().ToString('N')
    $typeResponse = Req POST "/api/colleges/$collegeId/workspace/qualification-types" $school @{ name=$typeName } $schoolToken.token
    Check 'Create qualification type' $typeResponse 201
    $testTypeId = ($typeResponse.Content | ConvertFrom-Json).id
    $parsedTypeId = [guid]::Empty
    if (-not [guid]::TryParse($testTypeId, [ref]$parsedTypeId)) { $testTypeId = $null; throw 'Unexpected qualification type id; manual cleanup required.' }
    $qualificationName = 'Temp-' + [guid]::NewGuid().ToString('N')
    $qualificationBody = @{ name=$qualificationName; typeId=$testTypeId; level=1 }
    Check 'Other college type denied' (Req POST "/api/colleges/$collegeId/workspace/qualifications" $school @{ name=$qualificationName; typeId=[guid]::NewGuid().ToString(); level=1 } $schoolToken.token) 400
    $qualResult = Req POST "/api/colleges/$collegeId/workspace/qualifications" $school $qualificationBody $schoolToken.token
    Check 'Create qualification' $qualResult 201
    $testQualificationId = ($qualResult.Content | ConvertFrom-Json).id
    $parsedQualificationId = [guid]::Empty
    if (-not [guid]::TryParse($testQualificationId, [ref]$parsedQualificationId)) { $testQualificationId = $null; throw 'Unexpected qualification id; manual cleanup required.' }
    Check 'Duplicate qualification denied' (Req POST "/api/colleges/$collegeId/workspace/qualifications" $school $qualificationBody $schoolToken.token) 409
    $qualificationBody.level = 2
    Check 'Update own qualification' (Req PUT "/api/colleges/$collegeId/workspace/qualifications/$testQualificationId" $school $qualificationBody $schoolToken.token) 204
    Check 'Other college qualification denied' (Req PUT "/api/colleges/$collegeId/workspace/qualifications/$([guid]::NewGuid())" $school $qualificationBody $schoolToken.token) 404
    $otherTypeName = 'Temp-' + [guid]::NewGuid().ToString('N')
    $otherTypeResult = Req POST "/api/colleges/$otherCollegeId/workspace/qualification-types" $other @{ name=$otherTypeName } $otherToken.token
    Check 'Create second college type' $otherTypeResult 201
    $otherTypeId = ($otherTypeResult.Content | ConvertFrom-Json).id
    $parsedOtherType = [guid]::Empty
    if (-not [guid]::TryParse($otherTypeId, [ref]$parsedOtherType)) { $otherTypeId = $null; throw 'Unexpected type id; manual cleanup required.' }
    $otherQualificationName = 'Temp-' + [guid]::NewGuid().ToString('N')
    $otherQualResult = Req POST "/api/colleges/$otherCollegeId/workspace/qualifications" $other @{ name=$otherQualificationName; typeId=$otherTypeId; level=1 } $otherToken.token
    Check 'Create second college qualification' $otherQualResult 201
    $otherQualificationId = ($otherQualResult.Content | ConvertFrom-Json).id
    $parsedOtherQualification = [guid]::Empty
    if (-not [guid]::TryParse($otherQualificationId, [ref]$parsedOtherQualification)) { $otherQualificationId = $null; throw 'Unexpected qualification id; manual cleanup required.' }
    Check 'Actual cross-college qualification denied' (Req POST "/api/colleges/$collegeId/workspace/courses" $school @{ name='Cross college'; code='CROSS'; description=''; qualificationId=$otherQualificationId } $schoolToken.token) 400
    $dbProbeId = [guid]::NewGuid().ToString()
    $probeCode = 'P' + [guid]::NewGuid().ToString('N')
    $sql = "SET QUOTED_IDENTIFIER ON; DECLARE @rejected bit=0; BEGIN TRAN; BEGIN TRY INSERT INTO Course (Id, CollegeId, CourseCode, CourseName, Description, QualificationId, IsActive) VALUES ('$dbProbeId', '$collegeId', '$probeCode', 'Temporary probe', '', '$otherQualificationId', 1); END TRY BEGIN CATCH IF ERROR_NUMBER() = 547 SET @rejected=1 ELSE THROW; END CATCH; ROLLBACK; IF @rejected=0 THROW 50001, 'Database allowed a cross-college qualification.', 1;"
    docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Database cross-college constraint verification failed.' }
    Write-Output 'Database cross-college relation denied'
    $testYear = 9000 + (Get-Random -Minimum 0 -Maximum 1000)
    $trimesterBody = @{ academicYear=$testYear; trimesterNumber=1 }
    $trimesterResult = Req POST "/api/colleges/$collegeId/workspace/trimesters" $school $trimesterBody $schoolToken.token
    Check 'Create trimester' $trimesterResult 201
    $testTrimesterId = ($trimesterResult.Content | ConvertFrom-Json).id
    $parsedTrimesterId = [guid]::Empty
    if (-not [guid]::TryParse($testTrimesterId, [ref]$parsedTrimesterId)) { $testTrimesterId = $null; throw 'Unexpected trimester id; manual cleanup required.' }
    Check 'Duplicate trimester denied' (Req POST "/api/colleges/$collegeId/workspace/trimesters" $school $trimesterBody $schoolToken.token) 409
    $trimesterBody.trimesterNumber = 2
    Check 'Update own trimester' (Req PUT "/api/colleges/$collegeId/workspace/trimesters/$testTrimesterId" $school $trimesterBody $schoolToken.token) 204
    Check 'Other college trimester denied' (Req PUT "/api/colleges/$collegeId/workspace/trimesters/$([guid]::NewGuid())" $school $trimesterBody $schoolToken.token) 404
    $qualResponse = Req GET "/api/colleges/$collegeId/workspace/qualifications" $school $null $null
    $qualifications = $qualResponse.Content | ConvertFrom-Json
    $qualification = $qualifications | Where-Object { $_.isActive } | Select-Object -First 1
    if (-not $qualification) { throw 'An active IT qualification is required for this local smoke test.' }
    $courseBody = @{ name='Temporary test course'; code=('TEST' + [guid]::NewGuid().ToString('N')); description=''; qualificationId=$qualification.id }
    Check 'Course creation requires CSRF' (Req POST "/api/colleges/$collegeId/workspace/courses" $school $courseBody $null) 400
    $schoolToken = (Req GET '/api/auth/csrf' $school $null $null).Content | ConvertFrom-Json
    $createdCourse = Req POST "/api/colleges/$collegeId/workspace/courses" $school $courseBody $schoolToken.token
    if ([int]$createdCourse.StatusCode -ne 201 -and $createdCourse.GetResponseStream()) {
        $reader = New-Object System.IO.StreamReader($createdCourse.GetResponseStream())
        Write-Output ('Course error: ' + $reader.ReadToEnd())
    }
    Check 'Create course' $createdCourse 201
    $testCourseId = ($createdCourse.Content | ConvertFrom-Json).id
    $parsedCourseId = [guid]::Empty
    if (-not [guid]::TryParse($testCourseId, [ref]$parsedCourseId)) { $testCourseId = $null; throw 'Unexpected course id; manual cleanup required.' }
    $otherCourseCode = 'TEST' + [guid]::NewGuid().ToString('N')
    $otherCourseResult = Req POST "/api/colleges/$otherCollegeId/workspace/courses" $other @{ name='Temporary other college course'; code=$otherCourseCode; description=''; qualificationId=$otherQualificationId } $otherToken.token
    Check 'Create second college course' $otherCourseResult 201
    $otherCourseId = ($otherCourseResult.Content | ConvertFrom-Json).id
    $parsedOtherCourse = [guid]::Empty
    if (-not [guid]::TryParse($otherCourseId, [ref]$parsedOtherCourse)) { $otherCourseId = $null; throw 'Unexpected course id; manual cleanup required.' }
    Check 'Actual other college course update denied' (Req PUT "/api/colleges/$collegeId/workspace/courses/$otherCourseId" $school $courseBody $schoolToken.token) 404
    $firstCollegeCourses = (Req GET "/api/colleges/$collegeId/workspace/courses" $school $null $null).Content | ConvertFrom-Json
    if ($firstCollegeCourses | Where-Object { $_.id -eq $otherCourseId }) { throw 'Second college course leaked into first college list.' }
    Check 'Duplicate course code denied' (Req POST "/api/colleges/$collegeId/workspace/courses" $school $courseBody $schoolToken.token) 409
    $courseBody.name = 'Temporary test course updated'
    Check 'Update own course' (Req PUT "/api/colleges/$collegeId/workspace/courses/$testCourseId" $school $courseBody $schoolToken.token) 204
    Check 'Update other course denied' (Req PUT "/api/colleges/$collegeId/workspace/courses/$([guid]::NewGuid())" $school $courseBody $schoolToken.token) 404
    $outcomePath = "/api/colleges/$collegeId/courses/$testCourseId/learning-outcomes"
    Check 'Other course outcomes denied' (Req GET "/api/colleges/$collegeId/courses/$([guid]::NewGuid())/learning-outcomes" $school $null $null) 404
    $outcomeResult = Req POST $outcomePath $school @{ name='Temporary outcome'; description='Test outcome' } $schoolToken.token
    Check 'Create learning outcome' $outcomeResult 201
    $testOutcomeId = ($outcomeResult.Content | ConvertFrom-Json).id
    $parsedOutcomeId = [guid]::Empty
    if (-not [guid]::TryParse($testOutcomeId, [ref]$parsedOutcomeId)) { $testOutcomeId = $null; throw 'Unexpected outcome id; manual cleanup required.' }
    Check 'Update learning outcome' (Req PUT "$outcomePath/$testOutcomeId" $school @{ name='Temporary outcome updated'; description='Updated outcome' } $schoolToken.token) 204
    Check 'Other college outcome denied' (Req PUT "/api/colleges/$([guid]::NewGuid())/courses/$testCourseId/learning-outcomes/$testOutcomeId" $school @{ name='Test'; description='Test' } $schoolToken.token) 403
    $offeringBody = @{ courseId=$testCourseId; trimesterId=$testTrimesterId; tutorId=$memberId }
    Check 'Other college course denied' (Req POST "/api/colleges/$collegeId/workspace/offerings" $school @{ courseId=[guid]::NewGuid().ToString(); trimesterId=$testTrimesterId; tutorId=$memberId } $schoolToken.token) 400
    Check 'Non-tutor assignment denied' (Req POST "/api/colleges/$collegeId/workspace/offerings" $school @{ courseId=$testCourseId; trimesterId=$testTrimesterId; tutorId=$collegeAdminId } $schoolToken.token) 400
    $offeringResult = Req POST "/api/colleges/$collegeId/workspace/offerings" $school $offeringBody $schoolToken.token
    Check 'Create course offering' $offeringResult 201
    $testOfferingId = ($offeringResult.Content | ConvertFrom-Json).id
    $parsedOfferingId = [guid]::Empty
    if (-not [guid]::TryParse($testOfferingId, [ref]$parsedOfferingId)) { $testOfferingId = $null; throw 'Unexpected offering id; manual cleanup required.' }
    Check 'Duplicate offering denied' (Req POST "/api/colleges/$collegeId/workspace/offerings" $school $offeringBody $schoolToken.token) 409
    Check 'Update own offering' (Req PUT "/api/colleges/$collegeId/workspace/offerings/$testOfferingId" $school $offeringBody $schoolToken.token) 204
    Check 'Other college offering denied' (Req PUT "/api/colleges/$collegeId/workspace/offerings/$([guid]::NewGuid())" $school $offeringBody $schoolToken.token) 404
    Check 'Other college student denied' (Req POST "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students" $school @{ studentId=[guid]::NewGuid().ToString() } $schoolToken.token) 400
    $enrolmentResult = Req POST "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students" $school @{ studentId=$memberId } $schoolToken.token
    Check 'Enrol college student' $enrolmentResult 201
    $testEnrolmentId = ($enrolmentResult.Content | ConvertFrom-Json).id
    $parsedEnrolmentId = [guid]::Empty
    if (-not [guid]::TryParse($testEnrolmentId, [ref]$parsedEnrolmentId)) { $testEnrolmentId = $null; throw 'Unexpected enrolment id; manual cleanup required.' }
    Check 'Duplicate enrolment denied' (Req POST "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students" $school @{ studentId=$memberId } $schoolToken.token) 409
    Check 'Assigned tutor role removal denied' (Req DELETE "/api/colleges/$collegeId/workspace/members/$memberId/roles/Tutor" $school $null $schoolToken.token) 409
    Check 'Enrolled student role removal denied' (Req DELETE "/api/colleges/$collegeId/workspace/members/$memberId/roles/Student" $school $null $schoolToken.token) 409
    $enrolments = (Req GET "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students" $school $null $null).Content | ConvertFrom-Json
    if (-not ($enrolments | Where-Object { $_.studentId -eq $memberId })) { throw 'Enrolment not returned.' }
    Check 'Remove score-free enrolment' (Req DELETE "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students/$memberId" $school $null $schoolToken.token) 204
    $reEnrolment = Req POST "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students" $school @{ studentId=$memberId } $schoolToken.token
    Check 'Re-enrol student' $reEnrolment 201
    $testEnrolmentId = ($reEnrolment.Content | ConvertFrom-Json).id
    if (-not [guid]::TryParse($testEnrolmentId, [ref]$parsedEnrolmentId)) { $testEnrolmentId = $null; throw 'Unexpected enrolment id; manual cleanup required.' }
    $assessmentTypeName = 'Temp-' + [guid]::NewGuid().ToString('N')
    $assessmentTypeResult = Req POST "/api/colleges/$collegeId/assessment-types" $school @{ name=$assessmentTypeName } $schoolToken.token
    Check 'Create assessment type' $assessmentTypeResult 201
    $testAssessmentTypeId = ($assessmentTypeResult.Content | ConvertFrom-Json).id
    $parsedAssessmentTypeId = [guid]::Empty
    if (-not [guid]::TryParse($testAssessmentTypeId, [ref]$parsedAssessmentTypeId)) { $testAssessmentTypeId = $null; throw 'Unexpected assessment type id; manual cleanup required.' }
    $assessmentPath = "/api/colleges/$collegeId/offerings/$testOfferingId/assessments"
    $assessmentBody = @{ name='Temporary assessment'; typeId=$testAssessmentTypeId; weight=60; score=100; outcomes=@(@{ learningOutcomeId=$testOutcomeId; score=100 }) }
    Check 'Other learning outcome denied' (Req POST $assessmentPath $school @{ name='Temporary assessment'; typeId=$testAssessmentTypeId; weight=60; score=100; outcomes=@(@{ learningOutcomeId=[guid]::NewGuid().ToString(); score=100 }) } $schoolToken.token) 400
    $assessmentResult = Req POST $assessmentPath $school $assessmentBody $schoolToken.token
    Check 'Create assessment' $assessmentResult 201
    $testAssessmentId = ($assessmentResult.Content | ConvertFrom-Json).id
    $parsedAssessmentId = [guid]::Empty
    if (-not [guid]::TryParse($testAssessmentId, [ref]$parsedAssessmentId)) { $testAssessmentId = $null; throw 'Unexpected assessment id; manual cleanup required.' }
    Check 'Assessment detail' (Req GET "$assessmentPath/$testAssessmentId" $school $null $null) 200
    Check 'Update unscored assessment' (Req PUT "$assessmentPath/$testAssessmentId" $school $assessmentBody $schoolToken.token) 204
    Check 'Assessment total weight denied' (Req POST $assessmentPath $school $assessmentBody $schoolToken.token) 409
    $scorePath = "/api/colleges/$collegeId/assessments/$testAssessmentId/scores"
    $sheetResponse = Req GET $scorePath $school $null $null
    Check 'Load college score sheet' $sheetResponse 200
    $sheet = $sheetResponse.Content | ConvertFrom-Json
    $mapping = $sheet.outcomes | Select-Object -First 1
    if (-not $mapping -or -not ($sheet.students | Where-Object { $_.studentId -eq $memberId })) { throw 'Score sheet is missing the test student or outcome.' }
    Check 'Foreign student score denied' (Req PUT "$scorePath/students/$([guid]::NewGuid())" $school @{ scores=@(@{ mappingId=$mapping.id; score=70 }) } $schoolToken.token) 400
    Check 'Score over maximum denied' (Req PUT "$scorePath/students/$memberId" $school @{ scores=@(@{ mappingId=$mapping.id; score=101 }) } $schoolToken.token) 400
    Check 'Save student scores' (Req PUT "$scorePath/students/$memberId" $school @{ scores=@(@{ mappingId=$mapping.id; score=70 }) } $schoolToken.token) 204
    Check 'Scored assessment update denied' (Req PUT "$assessmentPath/$testAssessmentId" $school $assessmentBody $schoolToken.token) 409
    Check 'Scored assessment deletion denied' (Req DELETE "$assessmentPath/$testAssessmentId" $school $null $schoolToken.token) 409
    Check 'Scored enrolment removal denied' (Req DELETE "/api/colleges/$collegeId/workspace/offerings/$testOfferingId/students/$memberId" $school $null $schoolToken.token) 409
    $sheet = (Req GET $scorePath $school $null $null).Content | ConvertFrom-Json
    $saved = $sheet.scores | Where-Object { $_.studentId -eq $memberId }
    if (-not $saved -or $saved.totalScore -ne 70) { throw 'Saved score was not returned correctly.' }
    $student = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $studentToken = (Req GET '/api/auth/csrf' $student $null $null).Content | ConvertFrom-Json
    Check 'Student login' (Req POST '/api/auth/login' $student @{ email=$memberEmail; password=$memberPassword; rememberMe=$false } $studentToken.token) 204
    Check 'Student password change required' (Req GET "/api/colleges/$collegeId/student/results" $student $null $null) 403
    $studentToken = (Req GET '/api/auth/csrf' $student $null $null).Content | ConvertFrom-Json
    $memberNewPassword = 'Updated_' + [guid]::NewGuid().ToString('N') + 'aA1!'
    Check 'Student changes password' (Req POST '/api/auth/change-password' $student @{ currentPassword=$memberPassword; newPassword=$memberNewPassword } $studentToken.token) 204
    $studentResult = Req GET "/api/colleges/$collegeId/student/results" $student $null $null
    Check 'Student own results' $studentResult 200
    $studentResultData = $studentResult.Content | ConvertFrom-Json
    $ownOffering = $studentResultData.offerings | Where-Object { $_.offeringId -eq $testOfferingId }
    if (-not ($ownOffering.assessments | Where-Object { $_.id -eq $testAssessmentId -and ($_.outcomes | Where-Object { $_.score -eq 70 }) })) { throw 'Student result did not contain the test score.' }
    Check 'Student other college denied' (Req GET "/api/colleges/$([guid]::NewGuid())/student/results" $student $null $null) 403
    Check 'Assigned tutor score sheet' (Req GET $scorePath $student $null $null) 200
    Check 'Tutor offerings' (Req GET "/api/colleges/$collegeId/tutor/offerings" $student $null $null) 200
    Check 'Tutor assigned assessments' (Req GET "/api/colleges/$collegeId/tutor/offerings/$testOfferingId/assessments" $student $null $null) 200
    Check 'Tutor assigned learning outcomes' (Req GET "/api/colleges/$collegeId/tutor/offerings/$testOfferingId/learning-outcomes" $student $null $null) 200
    Check 'Tutor unassigned offering denied' (Req GET "/api/colleges/$collegeId/tutor/offerings/$([guid]::NewGuid())/assessments" $student $null $null) 404
    $studentToken = (Req GET '/api/auth/csrf' $student $null $null).Content | ConvertFrom-Json
    Check 'Passing score cannot be retaken' (Req POST "$scorePath/students/$memberId/retakes" $student @{ mappingId=$mapping.id; score=75 } $studentToken.token) 409
    Check 'Assigned tutor updates scores' (Req PUT "$scorePath/students/$memberId" $student @{ scores=@(@{ mappingId=$mapping.id; score=40 }) } $studentToken.token) 204
    Check 'Retake score over maximum denied' (Req POST "$scorePath/students/$memberId/retakes" $student @{ mappingId=$mapping.id; score=101 } $studentToken.token) 400
    Check 'Record retake score' (Req POST "$scorePath/students/$memberId/retakes" $student @{ mappingId=$mapping.id; score=75 } $studentToken.token) 204
    Check 'Original score cannot be edited after retake' (Req PUT "$scorePath/students/$memberId" $student @{ scores=@(@{ mappingId=$mapping.id; score=72 }) } $studentToken.token) 409
    $retakeResult = (Req GET "/api/colleges/$collegeId/student/results" $student $null $null).Content | ConvertFrom-Json
    $retakeOffering = $retakeResult.offerings | Where-Object { $_.offeringId -eq $testOfferingId }
    if (-not ($retakeOffering.assessments | Where-Object { $_.id -eq $testAssessmentId -and ($_.outcomes | Where-Object { $_.score -eq 75 -and $_.isRetake }) })) { throw 'Student result did not contain the retake score.' }
    Check 'Tutor cannot create assessment type' (Req POST "/api/colleges/$collegeId/assessment-types" $student @{ name='Forbidden type' } $studentToken.token) 403
    $tutorAssessmentResult = Req POST $assessmentPath $student @{ name='Temporary tutor assessment'; typeId=$testAssessmentTypeId; weight=30; score=100; outcomes=@(@{ learningOutcomeId=$testOutcomeId; score=100 }) } $studentToken.token
    Check 'Tutor creates assigned assessment' $tutorAssessmentResult 201
    $testTutorAssessmentId = ($tutorAssessmentResult.Content | ConvertFrom-Json).id
    $parsedTutorAssessmentId = [guid]::Empty
    if (-not [guid]::TryParse($testTutorAssessmentId, [ref]$parsedTutorAssessmentId)) { $testTutorAssessmentId = $null; throw 'Unexpected assessment id; manual cleanup required.' }
    Check 'Tutor deletes unscored assessment' (Req DELETE "$assessmentPath/$testTutorAssessmentId" $student $null $studentToken.token) 204
    Check 'Tutor cannot create on unassigned offering' (Req POST "/api/colleges/$collegeId/offerings/$([guid]::NewGuid())/assessments" $student @{ name='Test'; typeId=$testAssessmentTypeId; weight=10; score=100; outcomes=@(@{ learningOutcomeId=$testOutcomeId; score=100 }) } $studentToken.token) 404
}
finally {
    if ($testTutorAssessmentId) {
        $sql = "SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON; BEGIN TRAN; IF EXISTS (SELECT 1 FROM Assessment WHERE Id = N'$testTutorAssessmentId' AND CollegeId = '$collegeId' AND CourseOfferingId = N'$testOfferingId') BEGIN DELETE FROM AssessmentLearningOutcome WHERE AssessmentId = N'$testTutorAssessmentId' AND CollegeId = '$collegeId'; DELETE FROM Assessment WHERE Id = N'$testTutorAssessmentId' AND CollegeId = '$collegeId'; END; COMMIT;"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary tutor assessment cleanup failed.' }
    }
    if ($testAssessmentId) {
        $sql = "SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON; BEGIN TRAN; IF EXISTS (SELECT 1 FROM Assessment WHERE Id = N'$testAssessmentId' AND CollegeId = '$collegeId' AND CourseOfferingId = N'$testOfferingId') BEGIN DELETE lo FROM StudentLOScore lo INNER JOIN StudentAssessmentScore s ON s.Id = lo.StudentAssessmentScoreId WHERE s.AssessmentId = N'$testAssessmentId' AND s.StudentId = N'$memberId' AND s.CollegeId = '$collegeId' AND lo.CollegeId = '$collegeId'; DELETE FROM StudentAssessmentScore WHERE AssessmentId = N'$testAssessmentId' AND StudentId = N'$memberId' AND CollegeId = '$collegeId'; DELETE FROM AssessmentLearningOutcome WHERE AssessmentId = N'$testAssessmentId' AND CollegeId = '$collegeId'; DELETE FROM Assessment WHERE Id = N'$testAssessmentId' AND CollegeId = '$collegeId'; END; COMMIT;"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary assessment cleanup failed.' }
    }
    if ($testAssessmentTypeId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM AssessmentType WHERE Id = N'$testAssessmentTypeId' AND CollegeId = '$collegeId' AND AssessmentTypeName = N'$assessmentTypeName';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary assessment type cleanup failed.' }
    }
    if ($testEnrolmentId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM StudentCourse WHERE Id = N'$testEnrolmentId' AND CollegeId = '$collegeId' AND CourseOfferingId = N'$testOfferingId' AND StudentId = N'$memberId';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary enrolment cleanup failed.' }
    }
    if ($testOfferingId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM TrimesterCourse WHERE Id = N'$testOfferingId' AND CollegeId = '$collegeId' AND CourseId = N'$testCourseId' AND TrimesterId = N'$testTrimesterId';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary offering cleanup failed.' }
    }
    if ($testOutcomeId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM LearningOutcome WHERE Id = N'$testOutcomeId' AND CollegeId = '$collegeId' AND CourseId = N'$testCourseId';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary learning outcome cleanup failed.' }
    }
    if ($testTrimesterId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Trimester WHERE Id = N'$testTrimesterId' AND CollegeId = '$collegeId' AND AcademicYear = $testYear;"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary trimester cleanup failed.' }
    }
    if (-not $testCourseId -and $courseBody -and $courseBody.code -match '^TEST[a-f0-9]{32}$' -and $collegeId -ne [guid]::Empty) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Course WHERE CourseCode = N'$($courseBody.code)' AND CourseName = N'Temporary test course' AND CollegeId = '$collegeId';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Unexpected temporary course cleanup failed.' }
    }
    if ($testCourseId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Course WHERE Id = N'$testCourseId' AND CollegeId = '$collegeId' AND CourseCode = N'$($courseBody.code)';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary course cleanup failed.' }
    }
    if ($testQualificationId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Qualification WHERE Id = N'$testQualificationId' AND CollegeId = '$collegeId' AND QualificationName = N'$qualificationName';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary qualification cleanup failed.' }
    }
    if ($testTypeId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM QualificationType WHERE Id = N'$testTypeId' AND CollegeId = '$collegeId' AND QualificationTypeName = N'$typeName';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary qualification type cleanup failed.' }
    }
    if ($otherCourseId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Course WHERE Id = N'$otherCourseId' AND CollegeId = '$otherCollegeId' AND CourseCode = N'$otherCourseCode';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Second college temporary course cleanup failed.' }
    }
    if ($otherQualificationId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Qualification WHERE Id = N'$otherQualificationId' AND CollegeId = '$otherCollegeId' AND QualificationName = N'$otherQualificationName';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Second college temporary qualification cleanup failed.' }
    }
    if ($otherTypeId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM QualificationType WHERE Id = N'$otherTypeId' AND CollegeId = '$otherCollegeId' AND QualificationTypeName = N'$otherTypeName';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Second college temporary type cleanup failed.' }
    }
    foreach ($account in @(@{ Id=$memberId; Email=$memberEmail }, @{ Id=$collegeAdminId; Email=$collegeAdminEmail }, @{ Id=$otherCollegeAdminId; Email=$otherCollegeAdminEmail }, @{ Id=$testId; Email=$testEmail })) {
        if ($account.Id) {
            $id = $account.Id; $email = $account.Email
            $sql = "SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON; BEGIN TRAN; IF EXISTS (SELECT 1 FROM AspNetUsers WHERE Id = N'$id' AND Email = N'$email') BEGIN DELETE FROM CollegeMembershipRoles WHERE UserId = N'$id'; DELETE FROM CollegeMemberships WHERE UserId = N'$id'; DELETE FROM AspNetUserRoles WHERE UserId = N'$id'; DELETE FROM AspNetUsers WHERE Id = N'$id' AND Email = N'$email'; END; COMMIT;"
            docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'Temporary test account cleanup failed.' }
        }
    }
    if ($otherCollegeId) {
        $sql = "SET QUOTED_IDENTIFIER ON; DELETE FROM Colleges WHERE Id = '$otherCollegeId' AND Code = N'$otherCode' AND Name = N'Temporary test college';"
        docker exec lota-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $envValues.MSSQL_SA_PASSWORD -C -d LOTA_db -b -Q $sql | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Temporary college cleanup failed.' }
    }
}
