import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/auth_repository.dart';
import '../utils/signup_validators.dart';
import '../widgets/auth_widgets.dart';
import '../widgets/form_fields.dart';
import 'verify_code_dialog.dart';

class SignupScreen extends StatefulWidget {
  final AuthRepository repository;

  const SignupScreen({super.key, required this.repository});

  @override
  State<SignupScreen> createState() => _SignupScreenState();
}

class _SignupScreenState extends State<SignupScreen> {
  final _email = TextEditingController();
  final _username = TextEditingController();
  final _password = TextEditingController();
  final _confirm = TextEditingController();

  String? _emailError;
  String? _usernameError;
  String? _passwordError;
  String? _confirmError;

  /// The line above the button: the server can't be reached, the email could
  /// not be sent, or the code part told the person to start again.
  String? _formError;
  bool _loading = false;

  @override
  void dispose() {
    _email.dispose();
    _username.dispose();
    _password.dispose();
    _confirm.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_loading) return; // a second click while the request runs does nothing

    final email = _email.text.trim();
    final username = _username.text.trim();
    final password = _password.text;

    final emailError = SignupValidators.email(email);
    final usernameError = SignupValidators.username(username);
    final passwordError = SignupValidators.password(password);
    final confirmError = SignupValidators.confirm(password, _confirm.text);

    setState(() {
      _emailError = emailError;
      _usernameError = usernameError;
      _passwordError = passwordError;
      _confirmError = confirmError;
      _formError = null;
    });
    // Nothing is sent while the form has errors, so no code email is wasted.
    if (emailError != null ||
        usernameError != null ||
        passwordError != null ||
        confirmError != null) {
      return;
    }

    setState(() => _loading = true);
    try {
      await widget.repository.signup(
        email: email,
        username: username,
        password: password,
      );
    } on SignupException catch (e) {
      if (!mounted) return;
      // Everything typed stays, so the person only fixes what is wrong.
      setState(() {
        _loading = false;
        switch (e.failure) {
          case SignupFailure.invalid:
            _applyFieldErrors(e.fieldErrors);
            if (e.fieldErrors.isEmpty) _formError = AppStrings.loginUnavailable;
          case SignupFailure.emailNotSent:
            _formError = AppStrings.signupEmailNotSent;
          case SignupFailure.unavailable:
            _formError = AppStrings.loginUnavailable;
        }
      });
      return;
    }
    if (!mounted) return;
    setState(() => _loading = false);

    final result = await showVerifyCodeDialog(
      context,
      repository: widget.repository,
      email: email,
      username: username,
      password: password,
    );
    if (!mounted || result == null)
      return; // closed with the X: back to the form

    if (result.verified) {
      context.go('/login?registered=1');
      return;
    }
    // The sign-up is over (expired, too many wrong codes, or a name was taken).
    setState(() {
      _formError = result.message;
      _applyFieldErrors(result.fieldErrors);
    });
  }

  /// Each backend message goes under its own field. Anything else becomes the
  /// line above the button.
  void _applyFieldErrors(Map<String, List<String>> errors) {
    _emailError = errors['email']?.firstOrNull;
    _usernameError = errors['username']?.firstOrNull;
    _passwordError = errors['password']?.firstOrNull;
    const shown = {'email', 'username', 'password'};
    final other = errors.entries
        .where((x) => !shown.contains(x.key))
        .expand((x) => x.value)
        .firstOrNull;
    if (other != null) _formError = other;
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.background,
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 440),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const AuthLogo(),
                const SizedBox(height: 16),
                const Text(
                  AppStrings.signupTitle,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontSize: 32,
                    fontWeight: FontWeight.w700,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 40),
                FormFieldBlock(
                  label: AppStrings.fieldEmail,
                  errorText: _emailError,
                  child: AppTextField(
                    controller: _email,
                    hint: AppStrings.hintEmail,
                    hasError: _emailError != null,
                    enabled: !_loading,
                    keyboardType: TextInputType.emailAddress,
                    onChanged: (_) {
                      if (_emailError != null) {
                        setState(() => _emailError = null);
                      }
                    },
                    onSubmitted: (_) => _submit(),
                  ),
                ),
                const SizedBox(height: 20),
                FormFieldBlock(
                  label: AppStrings.fieldUsername,
                  errorText: _usernameError,
                  helperText: AppStrings.helperUsername,
                  child: AppTextField(
                    controller: _username,
                    hint: AppStrings.hintUsername,
                    hasError: _usernameError != null,
                    enabled: !_loading,
                    onChanged: (_) {
                      if (_usernameError != null) {
                        setState(() => _usernameError = null);
                      }
                    },
                    onSubmitted: (_) => _submit(),
                  ),
                ),
                const SizedBox(height: 20),
                FormFieldBlock(
                  label: AppStrings.fieldPassword,
                  errorText: _passwordError,
                  child: AppTextField(
                    controller: _password,
                    hint: AppStrings.hintNewPassword,
                    hasError: _passwordError != null,
                    enabled: !_loading,
                    obscureText: true,
                    onChanged: (_) {
                      if (_passwordError != null) {
                        setState(() => _passwordError = null);
                      }
                    },
                    onSubmitted: (_) => _submit(),
                  ),
                ),
                const SizedBox(height: 20),
                FormFieldBlock(
                  label: AppStrings.fieldConfirmPassword,
                  errorText: _confirmError,
                  child: AppTextField(
                    controller: _confirm,
                    hint: AppStrings.hintConfirmPassword,
                    hasError: _confirmError != null,
                    enabled: !_loading,
                    obscureText: true,
                    onChanged: (_) {
                      if (_confirmError != null) {
                        setState(() => _confirmError = null);
                      }
                    },
                    onSubmitted: (_) => _submit(),
                  ),
                ),
                if (_formError != null) ...[
                  const SizedBox(height: 20),
                  AuthErrorLine(message: _formError!),
                ],
                const SizedBox(height: 32),
                AuthSubmitButton(
                  label: _loading
                      ? AppStrings.registering
                      : AppStrings.register,
                  onPressed: _loading ? null : _submit,
                ),
                const SizedBox(height: 20),
                AuthSwitchLink(
                  question: AppStrings.haveAccount,
                  action: AppStrings.logInLink,
                  onTap: () => context.go('/login'),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
