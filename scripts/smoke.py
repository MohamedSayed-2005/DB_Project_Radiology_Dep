"""End-to-end demo checks. Use a disposable local database and test calendar."""
import base64
import datetime as dt
import html
import json
import http.cookiejar
import re
import sys
import uuid
import urllib.error
import urllib.parse
import urllib.request
from zoneinfo import ZoneInfo, ZoneInfoNotFoundError

base = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5080"
assert urllib.parse.urlsplit(base).hostname in ("localhost", "127.0.0.1")
suffix = uuid.uuid4().hex[:8]
name = "Demo " + suffix
email = suffix + "@patient.test"
password = "Passw0rd!"
png = base64.b64decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhWpMKgAAAABJRU5ErkJggg==")
passed = 0

def check(ok, label):
    global passed
    assert ok, label
    print("PASS", label, flush=True)
    passed += 1

def find(pattern, text):
    match = re.search(pattern, text)
    if not match:
        raise RuntimeError(f"Missing {pattern}: " + ' '.join(re.sub('<[^>]*>', ' ', text).split())[:500])
    return html.unescape(match[1])

class Client:
    def __init__(self):
        self.http = urllib.request.build_opener(urllib.request.ProxyHandler({}),
            urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))

    def get(self, path, expected=200, body=None, mime=None, raw=False):
        req = urllib.request.Request(base + path, data=body, headers={"Content-Type": mime} if mime else {})
        try:
            response = self.http.open(req, timeout=30)
        except urllib.error.HTTPError as err:
            response = err
        self.url = response.geturl().removeprefix(base)
        data = response.read()
        assert response.status == expected, (path, response.status, self.url, data[:200])
        return data if raw else html.unescape(data.decode())

    def post(self, path, page, fields, upload=None, expected=200):
        token = find(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', self.get(page))
        fields = dict(fields, __RequestVerificationToken=token)
        if not upload:
            return self.get(path, expected, urllib.parse.urlencode(fields).encode(), "application/x-www-form-urlencoded")
        field, filename, content = upload
        key = uuid.uuid4().hex
        data = b""
        for k, v in fields.items():
            data += f'--{key}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode()
        data += f'--{key}\r\nContent-Disposition: form-data; name="{field}"; filename="{filename}"\r\nContent-Type: application/octet-stream\r\n\r\n'.encode()
        return self.get(path, expected, data + content + f"\r\n--{key}--\r\n".encode(), "multipart/form-data; boundary=" + key)

    def login(self, user, pwd=password):
        result = self.post("/Account/Login", "/Account/Login", {"Email": user, "Password": pwd})
        assert not self.url.startswith("/Account/Login"), result[:300]
        return result

anon, patient, staff, doctor, other, admin = [Client() for _ in range(6)]
check("Your scans" in anon.get("/") and "Dr. Mariam" in anon.get("/Doctors/Details/1"), "home and doctor profile")
public = anon.get("/Doctors")
check("Dr. Mariam Farouk" in public and "Dr. Omar Amin" in public and "tel:" not in public and "201000000001" not in public, "directory shows names without phone numbers")
check('href="tel:+201000000001"' in anon.get("/Doctors/Details/1"), "phone number appears on the profile")
check("/Account/Activate" not in anon.get("/Account/Login") + anon.get("/Account/Register"), "no activation links")
anon.get("/Account/Activate", 404)
anon.get("/Patients")
check(anon.url.startswith("/Account/Login"), "anonymous access blocked")
anon.get("/Account/Login", 400, b"Email=bad", "application/x-www-form-urlencoded")
check("sent to reception" in anon.post("/Home/Contact", "/Home/Contact",
    {"Name": name, "Email": email, "Message": "Test booking inquiry " + suffix}), "contact form")
patient.post("/Account/Register", "/Account/Register", {"Email": email, "FullName": name,
    "Phone": "01012345678", "DateOfBirth": "1997-05-14", "Password": password,
    "ConfirmPassword": password, "RoleId": 1}, ("Photo", "test.png", png))
profile = patient.login(email)
pid = find(r"Patient #(\d+)", profile)
photo = find(r'src="(/Files/Photo[^"]+)"', profile)
check(patient.get(photo, raw=True) == png, "signup, stored photo and patient portal")
anon.get("/uploads/patients/" + photo.split("=")[1], 404)
for path in ["/Admin", "/PatientRegistration/Create", "/Patients", "/Appointments/Book"]:
    patient.get(path, 403)
patient.get("/Patients/Details/1000", 404)
check("Patient #" in patient.get("/Patients/Mine"), "patient role and record isolation")
staff.login("nour.staff@hospital.test")
doctor.login("mariam.radiologist@hospital.test")
other.login("omar.radiologist@hospital.test")
admin.login("admin@hospital.test")
check("Page 2" in staff.get("/Patients?page=2") and name in staff.get("/Patients?search=" + suffix), "paging and search")
check("Department overview" in admin.get("/Admin"), "admin dashboard")
for role in ("Admin", "Staff", "Radiologist", "Technician", "Patient"):
    filtered = admin.get("/Admin/Employees?role=" + role)
    rows = re.findall(r'<td data-label="Role">([^<]+)</td>', filtered)
    check(bool(rows) and set(rows) == {role}, "filter accounts by " + role)
staff.get("/Admin/Employees?role=Patient", 403)
staff.get("/Admin", 403)
msg = admin.get("/Admin/Inquiries")
inquiry = find(r'/Admin/Resolve/(\d+)', msg)
check(suffix in msg and "Resolved" in staff.post("/Admin/Resolve/" + inquiry, "/Admin/Inquiries", {}), "inquiry inbox")
staff.post("/PatientRegistration/Create", "/PatientRegistration/Create", {"FullName": "Temporary " + suffix,
    "Phone": "01012345678", "DateOfBirth": "1996-03-11"}, ("Photo", "sample.png", png))
temp = find(r"/Patients/Details/(\d+)", staff.url)
edit = "/Patients/Edit/" + temp
updated = staff.post(edit, edit, {"PatientId": temp, "FullName": "Edited " + suffix, "Phone": "01112345678",
    "DateOfBirth": "1996-03-11"}, ("Photo", "new.png", png))
check("Edited " + suffix in updated, "Phase 1 registration and photo replacement")
staff.post("/Patients/Delete", "/Patients", {"id": temp})
staff.get("/Patients/Details/" + temp, 404)
check(True, "Phase 1 deletion")
staff.post("/PatientRegistration/Create", "/PatientRegistration/Create", {"FullName": "Link " + suffix,
    "Phone": "01012345678", "DateOfBirth": "1996-03-11"}, ("Photo", "sample.png", png))
pid_link = find(r"/Patients/Details/(\d+)", staff.url)
login_form = "/Account/CreatePatientLogin/" + pid_link
data = {"Email": "link" + email, "Password": password, "ConfirmPassword": password, "Role": "Admin"}
staff.post("/Account/Invite/" + pid_link, staff.url, {}, expected=404)
staff.post(login_form, "/Patients/Details/" + pid_link, data, expected=403)
patient.get(login_form, 403)
check("Create patient login" in admin.get("/Patients/Details/" + pid_link), "admin can set up existing patient access")
check("Patient login created" in admin.post(login_form, login_form, data), "admin creates patient login")
admin.get(login_form, 404)
check("link" + email in admin.get("/Admin/Employees"), "admin directory includes patient accounts")
linked = Client()
check("Patient #" + pid_link in linked.login("link" + email), "login opens the existing patient record")
linked.get("/Admin", 403)
linked.get(photo, 404)

tech, tech2 = Client(), Client()
tech.login("hana.technician@hospital.test")
tech2.login("yousef.technician@hospital.test")
for client in [tech, tech2, staff, doctor, admin, patient]:
    check("Change password" in client.get("/Account/Profile"), "personal profile and password link")
for client in [tech, other, staff, patient]:
    client.get("/Admin/Employees", 403)
    client.post("/Admin/CreateEmployee", "/Account/Profile", {}, expected=403)
tech.get("/Patients", 403)
tech.get("/Patients/Details/" + pid, 403)
tech.get("/Appointments/Book", 403)
tech.get(photo, 404)
check(True, "employee creation and technician scope enforced")
employee = "/Admin/CreateEmployee"
for role in ("Staff", "Technician", "Radiologist", "Admin"):
    new_email = role.lower() + suffix + "@hospital.test"
    fields = {"Role": role, "Email": new_email, "Password": password}
    if role != "Admin":
        fields.update(FullName="Employee " + role, Phone="01212345678")
    created = admin.post(employee, employee, fields)
    check("Account created" in created and new_email in created, "admin creates " + role)
    new_user = Client()
    new_user.login(new_email)
    check(new_email in new_user.get("/Account/Profile"), role + " sign-in and profile")
check("duplicate" in admin.post(employee, employee, fields), "duplicate employee rejected")
fields.update(Role="Patient", Email="fake" + suffix + "@hospital.test")
check("Choose an employee role" in admin.post(employee, employee, fields), "admin form accepts employee roles only")
pwd_form = "/Account/Password"
data = {"CurrentPassword": "not the password", "NewPassword": "Different!25", "ConfirmPassword": "Different!25"}
check("incorrect" in linked.post(pwd_form, pwd_form, data), "wrong password rejected")
data["CurrentPassword"] = password
check("Password changed" in linked.post(pwd_form, pwd_form, data), "password change forces sign-in")
linked.login("link" + email, "Different!25")

# Self-service ignores posted user IDs, roles, calendar and access fields.
profile_edit = "/Account/EditProfile"
for client, address, full_name in [(doctor, "mariam.radiologist@hospital.test", "Dr. Mariam Farouk"),
                                  (tech, "hana.technician@hospital.test", "Hana Hassan"),
                                  (staff, "nour.staff@hospital.test", "Nour Adel")]:
    changed = client.post(profile_edit, profile_edit, {"Email": address, "FullName": full_name,
        "Phone": "01222222222", "UserId": 1, "Role": "Admin", "Status": "Archived", "CalendarId": "bad"})
    check("Profile updated" in changed and "01222222222" in changed and "bad calendar" not in changed, "employee edits own phone")
    client.get("/Admin", 403)
check("01222222222" in anon.get("/Doctors/Details/1"), "radiologist profile updated publicly")
check("current password" in admin.post(profile_edit, profile_edit, {"Email": "failed@hospital.test"}), "email change needs password")
check("Profile updated" in admin.post(profile_edit, profile_edit, {"Email": "admin@hospital.test"}), "admin can edit own login")
client = Client()
client.login(email)
personal_email = "changed" + email
client.post(profile_edit, profile_edit, {"Email":personal_email, "CurrentPassword":password})
check(client.url.startswith("/Account/Login") and "Patient #" + pid in client.login(personal_email), "patient can change sign-in email")
patient = client
# Admin edits a login, suspends it, and archives it after confirmation.
accounts = "/Admin/Employees"
def edit_path(address):
    row = next(r for r in admin.get(accounts).split("<tr>") if "<small>" + address + "</small>" in r)
    return find(r'href="(/Admin/EditAccount/\d+)"', row)

edit_account = edit_path("staff" + suffix + "@hospital.test")
archive_account = edit_account.replace("EditAccount", "ArchiveAccount")
self_edit = edit_path("admin@hospital.test")
admin.post(self_edit.replace("EditAccount", "ArchiveAccount"), accounts, {}, expected=400)
check("cannot disable" in admin.post(self_edit, self_edit, {"Email": "admin@hospital.test", "Status": "Disabled"}), "no admin self-lockout")
for client in (staff, patient, doctor, tech):
    client.get(edit_account, 403)
    client.post(archive_account, "/Account/Profile", {}, expected=403)
updated_email = "edited" + suffix + "@hospital.test"
account_data = {"FullName": "Edited employee", "Email": updated_email, "Phone": "01234567890",
    "Password": "Changed!123", "Status": "Active", "Role": "Admin"}
check("Account updated" in admin.post(edit_account, edit_account, account_data), "admin edits staff login and password")
edited = Client()
edited.login(updated_email, "Changed!123")
check("Edited employee" in edited.get("/Account/Profile"), "saved employee details")
edited.get("/Admin", 403)
account_data.update(Status="Disabled", Password="")
check("Disabled" in admin.post(edit_account, edit_account, account_data), "disable with blank password")
edited.get("/Account/Profile")
check(edited.url.startswith("/Account/Login"), "disabled account loses existing access")
account_data.update(Status="Active")
admin.post(edit_account, edit_account, account_data)
edited.login(updated_email, "Changed!123")
page = admin.post(archive_account, accounts, {})
check("Account archived" in page and updated_email not in page, "archived employee removed from current directory")
edited.get("/Account/Profile")
check(edited.url.startswith("/Account/Login"), "archived login loses existing access")
archived = admin.get(accounts + "?role=Staff&status=Archived")
check(updated_email in archived and "Edited employee" in archived, "archive keeps staff identity")
admin.get(edit_account, 404)
admin.post(archive_account, accounts, {}, expected=404)
patient_edit = edit_path("link" + email)
check("Account updated" in admin.post(patient_edit, patient_edit, {"Email": "link" + email,
    "FullName": "Linked " + suffix, "Phone": "01122233344"}), "edit linked patient's profile")
check("Linked " + suffix in linked.get("/Patients/Mine"), "patient login and password preserved")

booking = "/Appointments/Book"
booking_page = staff.get(booking)
check("patientSearch" in booking_page and "Select a patient" not in booking_page and name not in booking_page, "no patient list embedded in booking")
check(name in staff.get(booking + "?patientId=" + pid), "booking from a profile keeps the right patient")
for term in (suffix, pid, "01012345678"):
    matches = json.loads(staff.get("/Patients/Search?term=" + term))
    check(any(str(p["id"]) == pid for p in matches) and len(matches) <= 8, "patient matches by " + term)
check(json.loads(staff.get("/Patients/Search?term=ZZZnomatches")) == [], "empty results")
for client in (patient, doctor, tech):
    client.get("/Patients/Search?term=Hana", 403)
check(True, "only reception and admins can search for bookings")
schedule = "/Doctors/Calendar/1"
try:
    now = dt.datetime.now(ZoneInfo("Africa/Cairo"))
except ZoneInfoNotFoundError:
    # Windows without tzdata. Read the app's proposed Cairo slot.
    suggested = find(r'name="LocalStart"[^>]+value="([^"]+)"', staff.get(booking))
    now = dt.datetime.fromisoformat(suggested) - dt.timedelta(minutes=1)
now = now.replace(second=0, microsecond=0)
start = now + dt.timedelta(minutes=7)
if start.minute in (0, 30):
    start += dt.timedelta(minutes=1)
def time(t):
    return t.strftime("%Y-%m-%dT%H:%M")
def book(t, p=pid, d=1, technician=1):
    return staff.post(booking, booking, {"PatientId": p, "DoctorId": d, "TechnicianId": technician,
        "ModalityId": 1, "BodyPart": "Brain", "ConfigTypeId": 1, "Priority": "Urgent", "Request": "Demo examination " + suffix, "LocalStart": time(t)})
check(all(f'id="{field}"' in booking_page for field in ("ModalityId", "BodyPart", "ConfigTypeId")), "three catalog selectors")
for modality, part, config in [(3, "Brain", 3), (4, "Brain", 3), (3, "Hand", 2), (1, "Brain", 3)]:
    invalid = staff.post(booking, booking, {"PatientId": pid, "DoctorId": 1, "TechnicianId": 1,
        "ModalityId": modality, "BodyPart": part, "ConfigTypeId": config, "Priority": "Routine",
        "Request": "Test invalid combination", "LocalStart": time(start)})
    check("valid modality" in invalid, "reject invalid exam combination")
for attempt in range(20):
    page = book(start)
    if "already booked" not in page:
        break
    start += dt.timedelta(minutes=30)
visit = staff.url
vid = find(r"/Appointments/Details/(\d+)", visit)
check("Appointment booked" in page and "Urgent" in page and "nour.staff@hospital.test" in page, "clinical assignment and creator")
def archive(address):
    return admin.post(edit_path(address).replace("EditAccount","ArchiveAccount"),accounts,{})
check("still booked" in archive("hana.technician@hospital.test"), "technician must finish a booked exam")
check("still booked" in archive("mariam.radiologist@hospital.test"), "doctor must resolve a booked exam")
check("Pending" in staff.get(schedule) or "Synced" in staff.get(schedule), "Google sync status is visible")
check("already booked" in book(start + dt.timedelta(minutes=29), pid_link, 2, 1), "different minute still overlaps")
check("already booked" in book(start, pid_link, 2, 1), "technician collision rejected")
check("already booked" in book(start, pid_link, 1, 2), "radiologist collision rejected")
check("already booked" in book(start, pid, 2, 2), "patient collision rejected")
other.get(visit, 404)
other.get(photo, 404)
other.get(schedule, 404)
tech2.get(visit, 404)
patient.post("/Appointments/Cancel/" + vid, visit, {"revision": 0}, expected=403)
check(True, "unassigned doctor, technician and patient permissions")
moved = start + dt.timedelta(days=2, minutes=13)
changed = staff.post("/Appointments/Reschedule/" + vid, visit, {"revision": 0, "localStart": time(moved)})
check("rescheduled" in changed and moved.strftime("%d %b %Y") in changed, "reschedule")
cancelled = staff.post("/Appointments/Cancel/" + vid, visit, {"revision": 1})
check("cancelled" in cancelled, "cancel")
check("changed" in tech.post("/Appointments/Perform/" + vid, visit, {"revision": 2}), "cancelled visit cannot be performed")
page = book(start)
visit = staff.url
vid = find(r"/Appointments/Details/(\d+)", visit)
check("Appointment booked" in page, "cancelled slot released")
perform = "/Appointments/Perform/" + vid
report = "/Appointments/Report/" + vid
for client in [admin, staff, patient, doctor]:
    client.post(perform, visit, {"revision": 0}, expected=403)
for client in [admin, staff, patient, tech]:
    client.post(report, visit, {"revision": 0, "decision": "Final"}, expected=403)
tech2.post(perform, "/Account/Profile", {"revision": 0}, expected=404)
other.post(report, "/Account/Profile", {"revision": 0}, expected=404)
check("changed" in doctor.post(report, visit, {"revision": 0, "decision": "Draft"}), "no reporting before study")
if start.date() != now.date():
    raise RuntimeError("Run this test with a free half-hour later today in Cairo.")
performed = tech.post(perform, visit, {"revision": 0, "PerformedBy": 2})
check("badge Performed" in performed and "Hana Hassan" in performed, "assigned technician creates a study")
check("changed" in tech.post(perform, visit, {"revision": 1}), "duplicate completion blocked")
check("Study #" in tech.get("/Account/Profile") and "Study #" in patient.get("/Patients/Mine"), "study in both histories")
check("Study #" in doctor.get(visit) and "Write report" in doctor.get(visit), "pending study ready for reporting")
check("type=\"file\"" not in tech.get(visit), "no technician uploads")
pdf = b"%PDF-1.4\n%Test report\n%%EOF"
draft = {"revision": 1, "decision": "Draft", "findings": "Private draft " + suffix, "DoctorId": 2}
check("valid PDF" in doctor.post(report, visit, draft, ("document", "scan.png", png)), "non-PDF report rejected")
saved = doctor.post(report, visit, draft, ("document", "test.pdf", pdf))
check("Draft saved privately" in saved and "test.pdf" in saved, "draft and document saved")
download = find(r'href="(/Files/Download/\d+)"', saved)
check(doctor.get(download, raw=True) == pdf, "author can retrieve draft attachment")
for client, code in [(staff, 403), (tech, 403), (patient, 404), (linked, 404), (other, 404)]:
    client.get(download, code)
check("Private draft" not in patient.get(visit) + patient.get("/Patients/Mine") + staff.get(visit) + tech.get(visit),
      "draft findings and files remain private")
check("Draft saved" in doctor.get("/Appointments?status=Draft"), "draft worklist")
check("needs a final report" in archive("mariam.radiologist@hospital.test"), "archive blocked for draft author")
check("Draft reports<strong>1" in admin.get("/Admin"), "draft dashboard counter")
draft.update(revision=2, findings="Revised findings")
replacement = doctor.post(report, visit, draft, ("document", "replacement.pdf", pdf))
check("Draft saved privately" in replacement and "replacement.pdf" in replacement and "test.pdf" not in replacement, "PDF can be replaced")
old_download = download
download = find(r'href="(/Files/Download/\d+)"', replacement)
doctor.get(old_download, 404)
draft.update(revision=3, decision="Final")
check("required to finalize" in doctor.post(report, visit, draft), "impression mandatory on finalization")
draft.update(impression="Example impression")
final = doctor.post(report, visit, draft)
check("badge Reported" in final and "Final report" in final, "finalization changes visit and report together")
draft.update(revision=4, findings="Overwrite attempt")
check("Overwrite attempt" not in doctor.post(report, visit, draft), "final report is immutable")
check("Revised findings" in patient.get("/Patients/Mine") and "Example impression" in patient.get(visit),
      "only final findings and impression visible to patient")
check(patient.get(download, raw=True) == pdf, "final PDF released to patient")
patient.get(old_download, 404)
check("replacement.pdf" in patient.get(visit), "current PDF survives finalization with no new upload")
linked.get(download, 404)
linked.get(visit, 404)
other.get(download, 404)
book(start, pid_link, 2, 2)
second = staff.url
second_id = find(r"/Appointments/Details/(\d+)", second)
tech2.post("/Appointments/Perform/" + second_id, second, {"revision": 0})
other.post("/Appointments/Report/" + second_id, second, {"revision": 1, "decision": "Final",
    "findings": "No attachment", "impression": "Complete"})
released = linked.get(second)
check("No attachment" in released and "Final report" in released and "/Files/Download/" not in released, "final report without an upload")
dashboard = admin.get("/Admin")
check(now.strftime("%Y-%m") in dashboard and "Hana Hassan" in dashboard and "Draft reports<strong>0" in dashboard,
      "monthly studies, workloads and finalization counters")
check("cannot be deleted" in staff.post("/Patients/Delete", "/Patients", {"id": pid}), "patient history protected")
check("Example impression" in doctor.get(visit), "completed report before archiving")
check("Appointment booked" in book(start + dt.timedelta(minutes=30)), "back-to-back appointments allowed")
next_visit = staff.url
next_id = find(r"/Appointments/Details/(\d+)", next_visit)
overlap = staff.post("/Appointments/Reschedule/" + next_id, next_visit,
    {"revision": 0, "localStart": time(start + dt.timedelta(minutes=11))})
check("already booked" in overlap, "reschedule blocks partial overlap")
staff.post("/Appointments/Cancel/" + next_id, next_visit, {"revision": 0})
check("Account archived" in archive("mariam.radiologist@hospital.test"), "final report and uploaded PDF do not block archiving")
check("Account archived" in archive("hana.technician@hospital.test"), "completed study does not block archiving")
check("Account archived" in archive("nour.staff@hospital.test"), "bookings and uploads do not block staff archiving")
check("Dr. Mariam" not in anon.get("/Doctors") and "Hana Hassan" not in admin.get(booking), "archived clinicians excluded from new work")
check("Dr. Mariam" in patient.get(visit) and "Hana Hassan" in patient.get(visit) and patient.get(download,raw=True)==pdf, "historical study, doctor and PDF preserved")
check("Account archived" in archive(personal_email), "patient with uploads can be archived")
check(name in admin.get("/Patients/Details/" + pid), "archived patient's medical record remains")
check("Archived" in admin.get(accounts+"?status=Archived") and "mariam.radiologist@hospital.test" in admin.get(accounts+"?status=All"), "archive and all status filters")
patient.get(visit)
check(patient.url.startswith("/Account/Login"), "patient sign-in revoked immediately")
patient = linked
patient.post("/Account/Logout", "/Patients/Mine", {})
patient.get(visit)
check(patient.url.startswith("/Account/Login"), "logout")
print(passed, "checks passed")
