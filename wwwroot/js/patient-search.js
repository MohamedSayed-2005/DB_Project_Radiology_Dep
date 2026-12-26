const search = document.querySelector('#patientSearch');
const patientId = document.querySelector('#PatientId');
const results = document.querySelector('#patientResults');
const message = document.querySelector('#searchStatus');
let timer;

function choosePatient(patient) {
    patientId.value = patient.id;
    search.value = patient.name + ' · #' + patient.id;
    search.setCustomValidity('');
    results.replaceChildren();
    message.textContent = 'Patient selected';
    search.focus();
}

async function findPatients(term) {
    try {
        const response = await fetch('/Patients/Search?term=' + encodeURIComponent(term));
        if (!response.ok) throw new Error();
        const patients = await response.json();
        // Ignore results if the user has already typed something else or left the field.
        if (search.value.trim() !== term || document.activeElement !== search) return;
        results.replaceChildren();
        message.textContent = patients.length ? 'Choose a patient from the results.' : 'No patients found.';
        for (const patient of patients) {
            const button = document.createElement('button');
            button.type = 'button';
            button.textContent = patient.name + ' · #' + patient.id;
            button.onclick = () => choosePatient(patient);
            results.append(button);
        }
    } catch {
        message.textContent = 'Could not load patients. Try again.';
    }
}

search.oninput = () => {
    // Typing after a selection must never book the previously selected patient.
    patientId.value = '';
    search.setCustomValidity('Select a patient from the search results.');
    clearTimeout(timer);
    results.replaceChildren();
    const term = search.value.trim();
    message.textContent = term ? 'Searching…' : '';
    if (term) timer = setTimeout(() => findPatients(term), 200);
};

search.onfocus = () => {
    if (!Number(patientId.value) && search.value) search.oninput();
};
const picker = search.closest('.patient-search');
picker.onfocusout = event => {
    if (event.relatedTarget && !picker.contains(event.relatedTarget)) results.replaceChildren();
};
// On touch screens a tap can blur the input before the result button is clicked.
document.addEventListener('click', event => {
    if (!picker.contains(event.target)) results.replaceChildren();
});
picker.onkeydown = event => {
    if (event.key === 'Escape') {
        event.preventDefault();
        search.focus();
        results.replaceChildren();
    }
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        const next = event.target === search ? results.firstElementChild :
            event.key === 'ArrowDown' ? event.target.nextElementSibling : event.target.previousElementSibling;
        (next || search).focus();
    }
};
