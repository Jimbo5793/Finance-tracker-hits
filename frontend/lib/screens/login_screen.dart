import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/auth_repository.dart';
import '../data/auth_session.dart';
import '../widgets/auth_widgets.dart';
import '../widgets/form_fields.dart';

class LoginScreen extends StatefulWidget {
  final AuthRepository repository;
  final AuthSession session;

  /// True right after a sign-up was verified: shows "Account created".
  final bool showRegistered;
  final bool showReset;

  const LoginScreen({
    super.key,
    required this.repository,
    required this.session,
    this.showRegistered = false,
    this.showReset = false,
  });

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();

  String? _emailError;
  String? _passwordError;

  /// The line above the button: wrong password, or the server can't be reached.
  String? _formError;
  bool _loading = false;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_loading) return;

    final email = _email.text.trim();
    final password = _password.text;
    final emailError = email.isEmpty ? AppStrings.errorEmailRequired : null;
    final passwordError = password.isEmpty
        ? AppStrings.errorPasswordRequired
        : null;

    setState(() {
      _emailError = emailError;
      _passwordError = passwordError;
      _formError = null;
    });
    // Empty fields: show the messages and send nothing.
    if (emailError != null || passwordError != null) return;

    setState(() => _loading = true);
    try {
      final result = await widget.repository.login(
        email: email,
        password: password,
      );
      await widget.session.signIn(result.token, result.expiresAt);
      if (!mounted) return; // the router may already have moved on
      context.go('/wallets');
    } on LoginException catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        if (e.failure == LoginFailure.wrongCredentials) {
          // The email stays, the password is cleared.
          _password.clear();
          _formError = AppStrings.loginWrongCredentials;
        } else {
          // Nothing is wrong with what was typed, so keep it.
          _formError = AppStrings.loginUnavailable;
        }
      });
    }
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
                  AppStrings.loginTitle,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontSize: 32,
                    fontWeight: FontWeight.w700,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 40),
                if (widget.showRegistered || widget.showReset) ...[
                  AuthSuccessLine(
                    message: widget.showReset
                        ? AppStrings.recoverDone
                        : AppStrings.accountCreated,
                  ),
                  const SizedBox(height: 24),
                ],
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
                  label: AppStrings.fieldPassword,
                  errorText: _passwordError,
                  child: AppTextField(
                    controller: _password,
                    hint: AppStrings.hintPassword,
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
                const SizedBox(height: 8),
                Align(
                  alignment: Alignment.centerRight,
                  child: TextButton(
                    onPressed: _loading ? null : () => context.go('/forgot-password'),
                    style: TextButton.styleFrom(
                      foregroundColor: AppColors.textPrimary,
                      padding: EdgeInsets.zero,
                      minimumSize: const Size(0, 32),
                      tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                      textStyle: const TextStyle(
                        fontSize: 13,
                        fontWeight: FontWeight.w600,
                        decoration: TextDecoration.underline,
                      ),
                    ),
                    child: const Text(AppStrings.recoverLink),
                  ),
                ),
                if (_formError != null) ...[
                  const SizedBox(height: 20),
                  AuthErrorLine(message: _formError!),
                ],
                const SizedBox(height: 32),
                AuthSubmitButton(
                  label: _loading ? AppStrings.loggingIn : AppStrings.logIn,
                  onPressed: _loading ? null : _submit,
                ),
                const SizedBox(height: 20),
                AuthSwitchLink(
                  question: AppStrings.noAccount,
                  action: AppStrings.register,
                  onTap: () => context.go('/signup'),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
