// Enhanced Client-Side Validation
document.addEventListener('DOMContentLoaded', function () {

    // Real-time email validation
    const emailInputs = document.querySelectorAll('input[type="email"]');
    emailInputs.forEach(input => {
        input.addEventListener('blur', function () {
            const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
            const span = this.nextElementSibling;

            if (!emailRegex.test(this.value) && this.value !== '') {
                if (span && span.classList.contains('text-danger')) {
                    span.textContent = 'Please enter a valid email address';
                }
                this.classList.add('is-invalid');
            } else {
                this.classList.remove('is-invalid');
            }
        });
    });

    // Credit card validation (16 digits)
    const creditCardInput = document.querySelector('input[name="CreditCardNo"]');
    if (creditCardInput) {
        creditCardInput.addEventListener('blur', function () {
            const span = this.nextElementSibling;

            if (this.value.length !== 16 && this.value !== '') {
                if (span && span.classList.contains('text-danger')) {
                    span.textContent = 'Credit card must be exactly 16 digits';
                }
                this.classList.add('is-invalid');
            } else {
                this.classList.remove('is-invalid');
            }
        });
    }

    // Mobile number validation (8 digits starting with 8 or 9)
    const mobileInput = document.querySelector('input[name="MobileNo"]');
    if (mobileInput) {
        mobileInput.addEventListener('blur', function () {
            const mobileRegex = /^[89]\d{7}$/;
            const span = this.nextElementSibling;

            if (!mobileRegex.test(this.value) && this.value !== '') {
                if (span && span.classList.contains('text-danger')) {
                    span.textContent = 'Mobile must be 8 digits starting with 8 or 9';
                }
                this.classList.add('is-invalid');
            } else {
                this.classList.remove('is-invalid');
            }
        });
    }

    // Password confirmation validation
    const passwordInput = document.querySelector('input[name="Password"]');
    const confirmPasswordInput = document.querySelector('input[name="ConfirmPassword"]');

    if (passwordInput && confirmPasswordInput) {
        confirmPasswordInput.addEventListener('blur', function () {
            const span = this.nextElementSibling;

            if (this.value !== passwordInput.value && this.value !== '') {
                if (span && span.classList.contains('text-danger')) {
                    span.textContent = 'Passwords do not match';
                }
                this.classList.add('is-invalid');
            } else {
                this.classList.remove('is-invalid');
            }
        });

        passwordInput.addEventListener('input', function () {
            if (confirmPasswordInput.value !== '') {
                confirmPasswordInput.dispatchEvent(new Event('blur'));
            }
        });
    }
});
