// Session Timeout Warning 
(function () {
    let sessionTimeout = 1 * 60 * 1000; 
    let warningTime = 0.5 * 60 * 1000; 
    let warningShown = false;
    let timeoutId;
    let warningId;

    function resetSessionTimer() {
        clearTimeout(timeoutId);
        clearTimeout(warningId);
        warningShown = false;

        // Set warning timer
        warningId = setTimeout(showWarning, warningTime);

        // Set logout timer
        timeoutId = setTimeout(logoutUser, sessionTimeout);
    }

    function showWarning() {
        if (!warningShown) {
            warningShown = true;
            if (confirm('Your session will expire in 1 minute due to inactivity. Click OK to stay logged in.')) {
                // User clicked OK - extend session
                fetch('/Account/KeepAlive', { method: 'POST' })
                    .then(() => resetSessionTimer())
                    .catch(() => console.error('Failed to extend session'));
            }
        }
    }

    function logoutUser() {
        alert('Your session has expired due to inactivity. You will be redirected to the login page.');
        window.location.href = '/Account/Login';
    }

    // Reset timer on user activity
    if (document.querySelector('[data-user-authenticated="true"]')) {
        document.addEventListener('mousemove', resetSessionTimer);
        document.addEventListener('keypress', resetSessionTimer);
        document.addEventListener('click', resetSessionTimer);
        document.addEventListener('scroll', resetSessionTimer);

        // Start the timer
        resetSessionTimer();
    }
})();
