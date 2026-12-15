import 'dart:async';

import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/auth_repository.dart';
import '../utils/signup_validators.dart';
import '../widgets/auth_widgets.dart';
import '../widgets/form_fields.dart';

enum _Step { email, code, password }

/// Password recovery in three steps on one screen, like the design:
/// 1. the email, 2. the code from the email, 3. the new password.
///
/// The backend checks the code twice on purpose: step 2 sends email + code to see
/// whether the code is right, step 3 sends them again with the new password.
/// So the accepted code stays in memory (never saved) until the end.
class ForgotPasswordScreen extends StatefulWidget {
  final AuthRepository repository;

  const ForgotPasswordScreen({super.key, required this.repository});

  @override
  State<ForgotPasswordScreen> createState() => _ForgotPasswordScreenState();
}

class _ForgotPasswordScreenState extends State<ForgotPasswordScreen> {
  final _emailField = TextEditingController();
  final _codeField = TextEditingController();
  final _passwordField = TextEditingController();
  final _confirmField = TextEditingController();

  _Step _step = _Step.email;

  /// The address the code was sent to, and the code the backend accepted.
  String _email = '';
  String _code = '';

  String? _emailError;
  String? _codeError;
  String? _passwordError;
  String? _confirmError;

  /// The line above the button: no connection, or the email could not be sent.
  String? _formError;

  /// The code cannot be used any more (expired, used, no tries left), so the
  /// person needs a new one. Shows the "Request a new code" link.
  bool _codeDead = false;
  bool _loading = false;
  bool _resending = false;

  /// "A new code was sent" under the code field after a resend.
  String? _info;

  // The resend countdown compares with a deadline instead of counting ticks,
  // because browsers slow timers down in background tabs. It lives only in this
  // screen: a page reload resets it, so it stops accidental double clicks, not a
  // script (that needs a backend limit).
  static const _resendDelay = Duration(seconds: 30);
  Timer? _ticker;
  late DateTime _deadline;
  int _secondsLeft = 0;

  @override
  void dispose() {
    _ticker?.cancel();
    _emailField.dispose();
    _codeField.dispose();
    _passwordField.dispose();
    _confirmField.dispose();
    super.dispose();
  }

  void _startCountdown() {
    _deadline = DateTime.now().add(_resendDelay);
    _secondsLeft = _resendDelay.inSeconds;
    _ticker?.cancel();
    _ticker = Timer.periodic(const Duration(milliseconds: 250), (_) {
      final ms = _deadline.difference(DateTime.now()).inMilliseconds;
      final left = ms <= 0 ? 0 : (ms / 1000).ceil();
      if (!mounted) return;
      if (left != _secondsLeft) setState(() => _secondsLeft = left);
      if (left == 0) _ticker?.cancel();
    });
  }

  // ---------- step 1: ask for a code ----------

  Future<void> _sendCode() async {
    if (_loading) return;
    final email = _emailField.text.trim();
    final error = SignupValidators.email(email);
    setState(() {
      _emailError = error;
      _formError = null;
    });
    if (error != null) return; // nothing is sent, so no email is wasted

    setState(() => _loading = true);
    try {
      await widget.repository.requestPasswordReset(email);
      if (!mounted) return;
      setState(() {
        _loading = false;
        _email = email;
        _codeField.clear();
        _codeError = null;
        _codeDead = false;
        _info = null;
        _step = _Step.code;
      });
      _startCountdown();
    } on PasswordResetException catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        switch (e.failure) {
          case PasswordResetFailure.notRegistered:
            _emailError = e.message ?? AppStrings.recoverEmailNotRegistered;
          case PasswordResetFailure.invalid:
            _emailError = e.fieldErrors['email']?.firstOrNull;
            if (_emailError == null) _formError = AppStrings.loginUnavailable;
          case PasswordResetFailure.emailNotSent:
            _formError = AppStrings.signupEmailNotSent;
          default:
            _formError = AppStrings.loginUnavailable;
        }
      });
    }
  }

  // ---------- step 2: check the code ----------

  Future<void> _checkCode() async {
    if (_loading || _resending) return;
    final code = _codeField.text.trim();
    final error = SignupValidators.code(code);
    setState(() {
      _codeError = error;
      _codeDead = false;
      _formError = null;
      _info = null;
    });
    // A malformed code is not sent: it would use up one of the tries.
    if (error != null) return;

    setState(() => _loading = true);
    try {
      await widget.repository.confirmPasswordReset(email: _email, code: code);
      if (!mounted) return;
      setState(() {
        _loading = false;
        _code = code;
        _step = _Step.password;
      });
    } on PasswordResetException catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        switch (e.failure) {
          case PasswordResetFailure.wrongCode:
            _codeError = e.message ?? AppStrings.recoverCodeWrong;
          case PasswordResetFailure.codeUnusable:
            _codeError = e.message ?? AppStrings.recoverCodeUnusable;
            _codeDead = true;
          case PasswordResetFailure.invalid:
            _codeError = e.fieldErrors['code']?.firstOrNull;
            if (_codeError == null) _formError = AppStrings.loginUnavailable;
          default:
            _formError = AppStrings.loginUnavailable;
        }
      });
    }
  }

  // ---------- step 3: the new password ----------

  Future<void> _savePassword() async {
    if (_loading) return;
    final password = _passwordField.text;
    final passwordError = SignupValidators.password(password);
    final confirmError = SignupValidators.confirm(password, _confirmField.text);
    setState(() {
      _passwordError = passwordError;
      _confirmError = confirmError;
      _formError = null;
    });
    if (passwordError != null || confirmError != null) return;

    setState(() => _loading = true);
    try {
      await widget.repository.confirmPasswordReset(
        email: _email,
        code: _code,
        newPassword: password,
      );
      if (!mounted) return;
      context.go('/login?reset=1'); // the login screen says the password was changed
    } on PasswordResetException catch (e) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        switch (e.failure) {
          case PasswordResetFailure.invalid:
            _passwordError = e.fieldErrors['newpassword']?.firstOrNull;
            if (_passwordError == null) _formError = AppStrings.loginUnavailable;
          case PasswordResetFailure.codeUnusable || PasswordResetFailure.wrongCode:
            // The code died between step 2 and now (it was used or it expired).
            _passwordField.clear();
            _confirmField.clear();
            _codeField.clear();
            _codeError = e.message ?? AppStrings.recoverCodeUnusable;
            _codeDead = true;
            _step = _Step.code;
          default:
            _formError = AppStrings.loginUnavailable;
        }
      });
    }
  }

  /// "Resend code": asks for a new code for the same email (the old one stops
  /// working) and restarts the countdown. Not allowed while it is running.
  Future<void> _resend() async {
    if (_loading || _resending || _secondsLeft > 0) return;
    setState(() {
      _resending = true;
      _formError = null;
      _info = null;
      _codeError = null;
      _codeDead = false;
    });
    try {
      await widget.repository.requestPasswordReset(_email);
      if (!mounted) return;
      setState(() {
        _resending = false;
        _codeField.clear();
        _info = AppStrings.recoverResent(_email);
      });
      _startCountdown();
    } on PasswordResetException catch (e) {
      if (!mounted) return;
      setState(() {
        _resending = false;
        _formError = e.failure == PasswordResetFailure.emailNotSent
            ? AppStrings.signupEmailNotSent
            : AppStrings.loginUnavailable;
      });
    }
  }

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    final onPasswordStep = _step == _Step.password;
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
                Text(
                  onPasswordStep
                      ? AppStrings.recoverTitle
                      : AppStrings.recoverForgotTitle,
                  textAlign: TextAlign.center,
                  style: const TextStyle(
                    fontSize: 32,
                    fontWeight: FontWeight.w700,
                    color: AppColors.textPrimary,
                  ),
                ),
                SizedBox(height: onPasswordStep ? 40 : 20),
                if (_step == _Step.email) ..._emailStep(),
                if (_step == _Step.code) ..._codeStep(),
                if (_step == _Step.password) ..._passwordStep(),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _subtitle(String text) => Padding(
    padding: const EdgeInsets.only(bottom: 24),
    child: Text(
      text,
      style: const TextStyle(
        fontSize: 14,
        height: 1.5,
        color: AppColors.textSecondary,
      ),
    ),
  );

  List<Widget> _emailStep() => [
    _subtitle(AppStrings.recoverEmailSubtitle),
    FormFieldBlock(
      label: AppStrings.fieldEmail,
      errorText: _emailError,
      child: AppTextField(
        controller: _emailField,
        hint: AppStrings.recoverHintEmail,
        hasError: _emailError != null,
        enabled: !_loading,
        keyboardType: TextInputType.emailAddress,
        onChanged: (_) {
          if (_emailError != null) setState(() => _emailError = null);
        },
        onSubmitted: (_) => _sendCode(),
      ),
    ),
    if (_formError != null) ...[
      const SizedBox(height: 20),
      AuthErrorLine(message: _formError!),
    ],
    const SizedBox(height: 32),
    _RecoverButton(
      label: AppStrings.recoverAccount,
      loadingLabel: AppStrings.recoverSending,
      loading: _loading,
      onPressed: _sendCode,
    ),
    const SizedBox(height: 12),
    _TextLink(
      label: AppStrings.recoverBackToLogin,
      onTap: _loading ? null : () => context.go('/login'),
    ),
  ];

  List<Widget> _codeStep() => [
    _subtitle(AppStrings.recoverCodeSubtitle),
    FormFieldBlock(
      label: AppStrings.recoverFieldCode,
      errorText: _codeError,
      child: AppTextField(
        controller: _codeField,
        hint: AppStrings.recoverHintCode,
        hasError: _codeError != null,
        enabled: !_loading,
        keyboardType: TextInputType.number,
        onChanged: (_) {
          if (_codeError != null) {
            setState(() {
              _codeError = null;
              _codeDead = false;
            });
          }
        },
        onSubmitted: (_) => _checkCode(),
      ),
    ),
    if (_info != null) ...[
      const SizedBox(height: 20),
      AuthSuccessLine(message: _info!),
    ],
    if (_formError != null) ...[
      const SizedBox(height: 20),
      AuthErrorLine(message: _formError!),
    ],
    const SizedBox(height: 32),
    _RecoverButton(
      label: AppStrings.recoverAccount,
      loadingLabel: AppStrings.recoverChecking,
      loading: _loading,
      onPressed: _checkCode,
    ),
    // Not in the design: without it, an expired or used code is a dead end.
    // It waits for the countdown, so it cannot be clicked in a row.
    const SizedBox(height: 12),
    _TextLink(
      label: _resending
          ? AppStrings.recoverSending
          : _secondsLeft > 0
          ? AppStrings.recoverResendIn(_secondsLeft)
          : AppStrings.recoverResend,
      onTap: (_loading || _resending || _secondsLeft > 0) ? null : _resend,
    ),
  ];

  List<Widget> _passwordStep() => [
    FormFieldBlock(
      label: AppStrings.recoverFieldNewPassword,
      errorText: _passwordError,
      child: AppTextField(
        controller: _passwordField,
        hint: AppStrings.recoverHintPassword,
        hasError: _passwordError != null,
        enabled: !_loading,
        obscureText: true,
        onChanged: (_) {
          if (_passwordError != null) setState(() => _passwordError = null);
        },
        onSubmitted: (_) => _savePassword(),
      ),
    ),
    const SizedBox(height: 20),
    FormFieldBlock(
      label: AppStrings.recoverFieldConfirmPassword,
      errorText: _confirmError,
      child: AppTextField(
        controller: _confirmField,
        hint: AppStrings.recoverHintPassword,
        hasError: _confirmError != null,
        enabled: !_loading,
        obscureText: true,
        onChanged: (_) {
          if (_confirmError != null) setState(() => _confirmError = null);
        },
        onSubmitted: (_) => _savePassword(),
      ),
    ),
    if (_formError != null) ...[
      const SizedBox(height: 20),
      AuthErrorLine(message: _formError!),
    ],
    const SizedBox(height: 32),
    _RecoverButton(
      label: AppStrings.recoverSavePassword,
      loadingLabel: AppStrings.recoverSaving,
      loading: _loading,
      onPressed: _savePassword,
    ),
  ];
}

/// The big green button. While [loading] it is grey with a spinner and its own text
/// ("Sending recovery code..."), like the design.
class _RecoverButton extends StatelessWidget {
  final String label;
  final String loadingLabel;
  final bool loading;
  final VoidCallback onPressed;

  const _RecoverButton({
    required this.label,
    required this.loadingLabel,
    required this.loading,
    required this.onPressed,
  });

  @override
  Widget build(BuildContext context) {
    return FilledButton(
      onPressed: loading ? null : onPressed,
      style: FilledButton.styleFrom(
        backgroundColor: AppColors.primary,
        foregroundColor: AppColors.onPrimary,
        disabledBackgroundColor: AppColors.buttonDisabled,
        disabledForegroundColor: AppColors.buttonDisabledText,
        minimumSize: const Size.fromHeight(48),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
        textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
      ),
      child: loading
          ? Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                const SizedBox(
                  width: 16,
                  height: 16,
                  child: CircularProgressIndicator(
                    strokeWidth: 2,
                    color: AppColors.buttonDisabledText,
                  ),
                ),
                const SizedBox(width: 10),
                Text(loadingLabel),
              ],
            )
          : Text(label),
    );
  }
}

/// Plain bold text link under the button ("Back to Login").
class _TextLink extends StatelessWidget {
  final String label;
  final VoidCallback? onTap;
  const _TextLink({required this.label, required this.onTap});

  @override
  Widget build(BuildContext context) {
    return Center(
      child: TextButton(
        onPressed: onTap,
        style: TextButton.styleFrom(
          foregroundColor: AppColors.textPrimary,
          textStyle: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600),
        ),
        child: Text(label),
      ),
    );
  }
}
