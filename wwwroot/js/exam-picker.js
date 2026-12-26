// Each catalog entry is a combination offered by the department.
const catalog = JSON.parse(document.querySelector('#examCatalog').textContent);
const modality = document.querySelector('#ModalityId');
const bodyPart = document.querySelector('#BodyPart');
const configuration = document.querySelector('#ConfigTypeId');
const hint = document.querySelector('#examHint');

function showParts() {
    const exams = catalog.filter(exam => exam.modality === Number(modality.value));
    const parts = new Set(exams.map(exam => exam.part));
    bodyPart.disabled = parts.size === 0;
    bodyPart.replaceChildren(new Option(bodyPart.disabled ? 'Choose modality first' : 'Choose body part', ''));
    for (const part of parts) bodyPart.add(new Option(part, part));
    showConfigurations();
}

function showConfigurations() {
    const exams = catalog.filter(exam =>
        exam.modality === Number(modality.value) && exam.part === bodyPart.value);
    configuration.disabled = exams.length === 0;
    configuration.replaceChildren(new Option(configuration.disabled ? 'Choose body part first' : 'Choose configuration', ''));
    for (const exam of exams) configuration.add(new Option(exam.label, exam.config));
    if (exams.length === 1) configuration.value = exams[0].config;
    hint.textContent = exams.length === 1 && exams[0].label === 'Standard'
        ? 'Standard is the routine exam offered here. No contrast is administered for this option.'
        : 'Choose the configuration on the examination request.';
}

modality.onchange = showParts;
bodyPart.onchange = showConfigurations;

// Restore valid choices if the server returns a booking error.
showParts();
if (bodyPart.dataset.selected) {
    bodyPart.value = bodyPart.dataset.selected;
    showConfigurations();
    if (configuration.dataset.selected !== '0') configuration.value = configuration.dataset.selected;
}
