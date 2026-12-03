import '../core/strings.dart';

class SignupValidators {
  SignupValidators._();

  static final _email = RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$');
  static final _whitespace = RegExp(r'\s');
  static final _onlyLetters = RegExp(r'^\p{L}+$', unicode: true);
  static final _sixDigits = RegExp(r'^\d{6}$');

  static String? email(String value) {
    final v = value.trim();
    if (v.isEmpty) return AppStrings.errorEmailRequired;
    if (v.length > 255) return AppStrings.errorEmailTooLong;
    if (!_email.hasMatch(v)) return AppStrings.errorEmailInvalid;
    return null;
  }

  static String? username(String value) {
    final v = value.trim();
    if (v.isEmpty) return AppStrings.errorUsernameRequired;
    if (v.length < 3 || v.length > 30) return AppStrings.errorUsernameLength;
    if (_whitespace.hasMatch(v)) return AppStrings.errorUsernameSpaces;
    if (v.contains('@')) return AppStrings.errorUsernameAt;
    return null;
  }

  static String? password(String value) {
    if (value.isEmpty) return AppStrings.errorNewPasswordRequired;
    if (value.length < 8) return AppStrings.errorPasswordShort;
    if (value.length > 128) return AppStrings.errorPasswordLong;
    if (_onlyLetters.hasMatch(value)) return AppStrings.errorPasswordLetters;
    return null;
  }

  static String? confirm(String password, String confirm) {
    if (confirm.isEmpty) return AppStrings.errorConfirmRequired;
    if (confirm != password) return AppStrings.errorPasswordsDiffer;
    return null;
  }

  static String? code(String value) {
    final v = value.trim();
    if (v.isEmpty) return AppStrings.errorCodeRequired;
    if (!_sixDigits.hasMatch(v)) return AppStrings.errorCodeInvalid;
    return null;
  }
}
