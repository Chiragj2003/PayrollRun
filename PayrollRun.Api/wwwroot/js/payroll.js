// Payroll page: jQuery calls the Web API and updates the page.
$(function () {
  'use strict';

  // ---- Formatting ------------------------------------------------------------
  // Amounts come from the server (DECIMAL); the browser only formats them.
  const inr = new Intl.NumberFormat('en-IN', {
    style: 'currency', currency: 'INR', minimumFractionDigits: 0, maximumFractionDigits: 2,
  });
  const money = (value) => inr.format(value);
  const monthName = (month) => new Date(2000, month - 1, 1).toLocaleString('en-IN', { month: 'long' });
  const period = (month, year) => `${monthName(month)} ${year}`;
  const dateTime = (iso) => (iso ? new Date(iso).toLocaleString('en-IN', { dateStyle: 'medium', timeStyle: 'short' }) : '—');

  // ---- State -----------------------------------------------------------------
  const state = {
    month: Number($('#month').val()),
    year: Number($('#year').val()),
    runExists: null,   // true / false / null = unknown
    loading: false,
    running: false,
  };
  let activeLoad = null;
  const dialog = $('#confirm-dialog')[0];

  // ---- Events ----------------------------------------------------------------
  $('#month, #year').on('change', onPeriodChange);
  $('#retry-button').on('click', loadRun);
  $('#alert-close').on('click', hideAlert);

  // Ask for confirmation first - a finalised run can't be undone.
  $('#run-button').on('click', () => {
    $('#confirm-period').text(period(state.month, state.year));
    dialog.returnValue = '';
    dialog.showModal();
  });
  $(dialog).on('close', () => {
    if (dialog.returnValue === 'confirm') runPayroll();
  });

  loadRun();

  // ---- API calls -------------------------------------------------------------

  function onPeriodChange() {
    state.month = Number($('#month').val());
    state.year = Number($('#year').val());
    hideAlert();
    history.replaceState(null, '', `?month=${state.month}&year=${state.year}`);
    loadRun();
  }

  // GET /api/payroll/{month}/{year} - 404 means "not run yet"
  function loadRun() {
    // Cancel the previous request so an old response can't overwrite the selected month.
    if (activeLoad) activeLoad.abort();
    setLoading(true);

    const request = $.ajax({
      url: `/api/payroll/${state.month}/${state.year}`,
      dataType: 'json',
    });
    activeLoad = request;

    request
      .done(renderRun)
      .fail((xhr, textStatus) => {
        if (textStatus === 'abort') return;
        if (xhr.status === 404) {
          renderNotRun();
        } else {
          const error = readError(xhr);
          renderLoadFailed();
          showAlert('error', error.title, error.detail);
        }
      })
      .always(() => {
        if (activeLoad === request) {
          activeLoad = null;
          setLoading(false);
        }
      });
  }

  // POST /api/payroll/run
  function runPayroll() {
    const { month, year } = state;
    state.running = true;
    hideAlert();
    updateControls();

    $.ajax({
      url: '/api/payroll/run',
      method: 'POST',
      contentType: 'application/json',
      data: JSON.stringify({ month, year }),
      dataType: 'json',
    })
      .done((summary) => {
        showAlert('success', 'Payroll finalised.',
          `${period(month, year)}: ${summary.EmployeeCount} employees, total net pay ${money(summary.TotalNetPay)}.`);
      })
      .fail((xhr) => {
        const error = readError(xhr);
        showAlert('error', error.title, error.detail);
      })
      .always(() => {
        state.running = false;
        loadRun();
      });
  }

  // Errors from the API are ProblemDetails JSON: { title, detail, errors }
  function readError(xhr) {
    if (xhr.status === 0) {
      return { title: 'Cannot reach the server', detail: 'Check that the API is running, then try again.' };
    }
    const problem = xhr.responseJSON || {};
    const firstValidationMessage = Object.values(problem.errors || {}).flat()[0];
    return {
      title: problem.title || `Request failed (${xhr.status})`,
      detail: problem.detail || firstValidationMessage || 'Something went wrong. Please try again.',
    };
  }

  // ---- Rendering (.text() everywhere, so data can't inject HTML) ---------------

  function renderRun(data) {
    const summary = data.Summary;
    state.runExists = true;
    $('#empty').prop('hidden', true);
    $('#run-view').prop('hidden', false);

    $('#run-period').text(period(summary.Month, summary.Year));
    $('#run-meta').text(`Run #${summary.PayrollRunId} · finalised ${dateTime(summary.FinalisedAt)}`);

    $('#stat-employees').text(summary.EmployeeCount);
    $('#stat-gross').text(money(summary.TotalGrossPay));
    $('#stat-pf').text(money(summary.TotalPFDeduction));
    $('#stat-net').text(money(summary.TotalNetPay));

    $('#payroll-rows').empty().append(data.Lines.map(buildRow));

    $('#totals-label').text(`Total · ${summary.EmployeeCount} employees`);
    $('#total-gross').text(money(summary.TotalGrossPay));
    $('#total-pf').text(money(summary.TotalPFDeduction));
    $('#total-pt').text(money(summary.TotalProfessionalTax));
    $('#total-net').text(money(summary.TotalNetPay));
  }

  function buildRow(line) {
    const $employee = $('<td>').append(
      $('<div class="employee__name">').text(line.Name),
      $('<div class="employee__meta">').text(`${line.EmployeeCode} · ${line.DepartmentName}`));
    if (line.Remarks) $employee.append($('<div class="remark">').text(`⚠ ${line.Remarks}`));

    return $('<tr>').toggleClass('row--flagged', Boolean(line.Remarks)).append(
      $employee,
      numberCell(money(line.BasicSalary)),
      numberCell(line.WorkingDays),
      numberCell(line.DaysPresent),
      numberCell(money(line.GrossPay)),
      numberCell(money(line.PFDeduction)),
      numberCell(money(line.ProfessionalTax)),
      numberCell(money(line.NetPay)).addClass('num--strong'));
  }

  function numberCell(value) {
    return $('<td class="num">').text(value);
  }

  function renderNotRun() {
    state.runExists = false;
    $('#run-view').prop('hidden', true);
    $('#empty').prop('hidden', false);
    $('#retry-button').prop('hidden', true);
    $('#empty-title').text(`Payroll hasn't been run for ${period(state.month, state.year)}`);
    $('#empty-text').text('Run payroll to calculate salaries from attendance. The run is finalised straight away and can’t be changed afterwards.');
  }

  function renderLoadFailed() {
    state.runExists = null;
    $('#run-view').prop('hidden', true);
    $('#empty').prop('hidden', false);
    $('#retry-button').prop('hidden', false);
    $('#empty-title').text('Couldn’t load payroll');
    $('#empty-text').text('Something went wrong while loading this month.');
  }

  // ---- UI state --------------------------------------------------------------

  function setLoading(isLoading) {
    state.loading = isLoading;
    const hasRunOnScreen = !$('#run-view').prop('hidden');
    $('#results').attr('aria-busy', String(isLoading)).toggleClass('is-loading', isLoading);
    $('#loading').prop('hidden', !isLoading || hasRunOnScreen);
    if (isLoading && !hasRunOnScreen) $('#empty').prop('hidden', true);
    updateControls();
  }

  function updateControls() {
    // Disabled while busy or when the month is already finalised (the server also blocks a second run).
    $('#run-button').prop('disabled', state.loading || state.running || state.runExists !== false);
    $('#run-spinner').prop('hidden', !state.running);
    $('#run-label').text(state.running ? 'Running…' : state.runExists ? 'Already finalised' : 'Run payroll');
    $('#month, #year').prop('disabled', state.running);
  }

  function showAlert(kind, title, detail) {
    $('#alert')
      .attr('class', `alert alert--${kind}`)
      .attr('role', kind === 'error' ? 'alert' : 'status')
      .prop('hidden', false);
    $('#alert-title').text(title);
    $('#alert-detail').text(detail || '');
  }

  function hideAlert() {
    $('#alert').prop('hidden', true);
  }
});
