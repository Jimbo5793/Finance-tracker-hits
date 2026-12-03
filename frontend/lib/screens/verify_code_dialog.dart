import 'dart:async';

import 'package:flutter/material.dart';

import '../core/colors.dart';
import '../core/strings.dart';
import '../data/auth_repository.dart';
import '../utils/signup_validators.dart';
import '../widgets/form_fields.dart';

class VerifyDialogResult {
  final bool verified;

  /// The sign-up is over and the person has to register again. [message] and
  /// [fieldErrors] say why (expired, too many wrong codes, a name was taken).
  final String? message;
  final Map<String, List<String>> fieldErrors;

  const VerifyDialogResult.verified()
    : verified = true,
      message = null,
      fieldErrors = const {};
  const VerifyDialogResult.startOver({
    this.message,
    this.fieldErrors = const {},
  }) : verified = false;
}

/// "Enter Confirmation Code". [password] stays in memory only so that "Resend Code"
/// can call POST /auth/signup again (the backend has no resend endpoint).
Future<VerifyDialogResult?> showVerifyCodeDialog(
  BuildContext context, {
  required AuthRepository repository,
  required String email,
  required String username,
  required String password,
}) {
  return showDialog<VerifyDialogResult>(
    context: context,
    barrierDismissible: false,
    barrierColor: AppColors.scrim,
    builder: (_) => VerifyCodeDialog(
      repository: repository,
      email: email,
      username: username,
      password: password,
    ),
  );
}

class VerifyCodeDialog extends StatefulWidget {
  final AuthRepository repository;
  final String email;
  final String username;
  final String password;

  const VerifyCodeDialog({
    super.key,
    required this.repository,
    required this.email,
    required this.username,
    required this.password,
  });

  @override
  State<VerifyCodeDialog> createState() => _VerifyCodeDialogState();
}

class _VerifyCodeDialogState extends State<VerifyCodeDialog> {
  static const _resendDelay = Duration(seconds: 30);

  final _code = TextEditingController();

  String? _error;
  String? _helper;
  bool _verifying = false;
  bool _resending = false;

  // The countdown compares with a deadline instead of counting ticks, because
  // browsers slow timers down in background tabs.
  Timer? _ticker;
  late DateTime _deadline;
  int _secondsLeft = 0;

  bool get _busy => _verifying || _resending;

  @override
  void initState() {
    super.initState();
    _startCountdown(); // the first code was sent a moment ago
  }

  @override
  void dispose() {
    _ticker?.cancel();
    _code.dispose();
    super.dispose();
  }

  void _startCountdown() {
    _deadline = DateTime.now().add(_resendDelay);
    _secondsLeft = _resendDelay.inSeconds;
    _ticker?.cancel();
    _ticker = Timer.periodic(const Duration(milliseconds: 250), (_) {
      final ms = _deadline.difference(DateTime.now()).inMilliseconds;
      final left = ms <= 0 ? 0 : (ms / 1000).ceil();
      if (left == 0) _ticker?.cancel();
      if (left != _secondsLeft && mounted) setState(() => _secondsLeft = left);
    });
  }

  // ---------- confirm ----------

  Future<void> _confirm() async {
    if (_busy) return; // a second click while the request runs does nothing

    final error = SignupValidators.code(_code.text);
    setState(() {
      _error = error;
      _helper = null;
    });
    // An empty or malformed code is not sent: it would use up one of 5 tries.
    if (error != null) return;

    setState(() => _verifying = true);
    try {
      await widget.repository.verify(
        email: widget.email,
        code: _code.text.trim(),
      );
      if (!mounted) return;
      Navigator.of(context).pop(const VerifyDialogResult.verified());
    } on VerifyException catch (e) {
      if (!mounted) return;
      switch (e.failure) {
        case VerifyFailure.wrongCode:
          setState(() {
            _verifying = false;
            _error = AppStrings.errorCodeWrong(e.triesLeft);
          });
        case VerifyFailure.invalid:
          final names = e.fieldErrors.keys.where((k) => k != 'code');
          if (names.isEmpty) {
            setState(() {
              _verifying = false;
              _error = AppStrings.errorCodeInvalid;
            });
          } else {
            // The username or the email was taken while the code was pending.
            Navigator.of(
              context,
            ).pop(VerifyDialogResult.startOver(fieldErrors: e.fieldErrors));
          }
        case VerifyFailure.noTriesLeft:
          _startOver(AppStrings.signupTooManyTries);
        case VerifyFailure.expired:
          _startOver(AppStrings.signupCodeExpired);
        case VerifyFailure.noPendingSignup:
          _startOver(AppStrings.signupLost);
        case VerifyFailure.unavailable:
          setState(() {
            _verifying = false;
            _error = AppStrings.loginUnavailable;
          });
      }
    }
  }

  void _startOver(String message) {
    Navigator.of(context).pop(VerifyDialogResult.startOver(message: message));
  }

  // ---------- resend ----------

  Future<void> _resend() async {
    if (_busy || _secondsLeft > 0) return;
    setState(() {
      _resending = true;
      _error = null;
      _helper = null;
    });
    try {
      await widget.repository.signup(
        email: widget.email,
        username: widget.username,
        password: widget.password,
      );
      if (!mounted) return;
      _code.clear(); // the code that was typed belongs to the old email
      setState(() {
        _resending = false;
        _helper = AppStrings.codeResent;
      });
      _startCountdown();
    } on SignupException catch (e) {
      if (!mounted) return;
      final taken = e.fieldErrors.keys.any(
        (k) => k == 'username' || k == 'email',
      );
      if (e.failure == SignupFailure.invalid && taken) {
        Navigator.of(
          context,
        ).pop(VerifyDialogResult.startOver(fieldErrors: e.fieldErrors));
        return;
      }
      // No code went out, so the button is usable again right away.
      setState(() {
        _resending = false;
        _error = e.failure == SignupFailure.emailNotSent
            ? AppStrings.signupEmailNotSent
            : AppStrings.loginUnavailable;
      });
    }
  }

  // ---------- build ----------

  @override
  Widget build(BuildContext context) {
    const padding = EdgeInsets.symmetric(horizontal: 22);
    const textStyle = TextStyle(fontSize: 14, fontWeight: FontWeight.w600);
    final shape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(8),
    );

    final canResend = !_busy && _secondsLeft == 0;
    final resendLabel = _resending
        ? AppStrings.resending
        : (_secondsLeft > 0
              ? AppStrings.resendCodeIn(_secondsLeft)
              : AppStrings.resendCode);

    return PopScope(
      canPop: !_busy,
      child: Dialog(
        backgroundColor: AppColors.surface,
        surfaceTintColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(24),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
        child: SizedBox(
          width: 580,
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Expanded(
                      child: Text(
                        AppStrings.confirmCodeTitle,
                        style: TextStyle(
                          fontSize: 28,
                          fontWeight: FontWeight.w500,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: _busy
                          ? null
                          : () => Navigator.of(context).pop(),
                      icon: const Icon(Icons.close, size: 20),
                      color: AppColors.textSecondary,
                    ),
                  ],
                ),
                const SizedBox(height: 16),
                Text(
                  AppStrings.codeSentTo(widget.email),
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w600,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 24),
                FormFieldBlock(
                  label: AppStrings.fieldVerificationCode,
                  errorText: _error,
                  helperText: _helper,
                  child: AppTextField(
                    controller: _code,
                    hint: AppStrings.hintVerificationCode,
                    hasError: _error != null,
                    enabled: !_busy,
                    keyboardType: TextInputType.number,
                    onChanged: (_) {
                      if (_error != null) setState(() => _error = null);
                    },
                    onSubmitted: (_) => _confirm(),
                  ),
                ),
                const SizedBox(height: 24),
                const Divider(height: 1, color: AppColors.border),
                const SizedBox(height: 20),
                Row(
                  mainAxisAlignment: MainAxisAlignment.end,
                  children: [
                    OutlinedButton(
                      onPressed: canResend ? _resend : null,
                      style: OutlinedButton.styleFrom(
                        foregroundColor: AppColors.textPrimary,
                        backgroundColor: AppColors.surface,
                        disabledBackgroundColor: AppColors.surface,
                        disabledForegroundColor: AppColors.textMuted,
                        side: BorderSide(
                          color: canResend
                              ? AppColors.fieldBorder
                              : AppColors.border,
                        ),
                        // Fixed minimum width so the button does not jiggle while it counts down.
                        minimumSize: const Size(176, 46),
                        padding: padding,
                        textStyle: textStyle,
                        shape: shape,
                      ),
                      child: Text(resendLabel),
                    ),
                    const SizedBox(width: 10),
                    FilledButton(
                      onPressed: _busy ? null : _confirm,
                      style: FilledButton.styleFrom(
                        backgroundColor: AppColors.primary,
                        foregroundColor: AppColors.onPrimary,
                        disabledBackgroundColor: AppColors.buttonDisabled,
                        disabledForegroundColor: AppColors.buttonDisabledText,
                        minimumSize: const Size(0, 46),
                        padding: padding,
                        textStyle: textStyle,
                        shape: shape,
                      ),
                      child: _verifying
                          ? const Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                SizedBox(
                                  width: 16,
                                  height: 16,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: AppColors.buttonDisabledText,
                                  ),
                                ),
                                SizedBox(width: 8),
                                Text(AppStrings.confirming),
                              ],
                            )
                          : const Text(AppStrings.confirm),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
