class AppStrings {
  AppStrings._();

  // App shell
  static const appName = 'Finance Tracker';
  static const workspace = 'WORKSPACE';
  static const navWallets = 'Wallets';
  static const breadcrumbDashboard = 'Dashboard';
  static const userName = 'John Doe';
  static const userSubtitle = 'Personal Finance Tracker';
  static const userInitials = 'JD';
  static const walletNotFound = 'Wallet not found.';
  static const walletNotFoundMessage =
      'It may have been removed, or it is not yours.';
  static const backToWallets = 'Back to wallets';

  // Wallets screen
  static const walletsTitle = 'Wallets';
  static const walletsSubtitle = 'Your money, kept in its own currency.';
  static const addWallet = 'Add wallet';

  // Card
  static const balance = 'Balance';
  static String heldIn(String currency) => 'Held in $currency';

  // Wallet types
  static const typeCash = 'Cash';
  static const typeBankCard = 'Bank card';
  static const typePayPal = 'PayPal';
  static const typeEWallet = 'E-wallet';
  static const typeSavings = 'Savings';

  // Loading
  static const loadingWallets = 'Loading your wallets...';

  // Empty
  static const emptyTitle = 'No wallets yet.';
  static const emptyMessage =
      'Add your first wallet to keep its balance in one place.';

  // Error
  static const errorTitle = 'Could not load your wallets.';
  static const errorMessage = 'Please check your connection and try again.';
  static const retry = 'Retry';

  // Create wallet form
  static const createWalletTitle = 'Create wallet';
  static const createWalletSubtitle =
      'A separate place for a balance in one currency.';

  static const fieldType = 'Type';
  static const fieldName = 'Name (optional)';
  static const fieldCurrency = 'Currency';
  static const fieldStartingBalance = 'Starting balance';

  static const hintType = 'Select type';
  static const hintName = 'Leave blank';
  static const hintCurrency = 'Select currency';
  static const hintBalance = 'Enter amount';
  static const hintCurrenciesLoading = 'Loading currencies...';
  static const hintCurrenciesFailed = 'Could not load. Tap to retry.';

  static const helperName =
      'Leave empty for a backend-generated name, e.g. Cash #1.';
  static const helperNameRules =
      'No whitespace-only names. Maximum 50 characters. Duplicate names are not allowed.';
  static const helperBalance =
      'The amount in your wallet right now. 0 is allowed; use up to 2 decimal places.';

  static const errorTypeRequired = 'Choose a wallet type.';
  static const errorCurrencyRequired = 'Choose a currency.';
  static const errorNameSpaces = 'Name cannot be only spaces.';
  static const errorNameTooLong = 'Name can be at most 50 characters.';
  static const errorBalanceRequired = 'Enter a starting balance.';
  static const errorBalanceInvalid =
      'Enter a number ≥ 0, with up to 2 decimal places.';
  static const saveFailed = 'Could not save. Try again.';

  static const cancel = 'Cancel';
  static const save = 'Save';
  static const saving = 'Saving...';
  static const tryAgain = 'Try again';
  static const footerIdle = '';
  static const footerSaving = 'Please wait. Saving your wallet.';

  static String walletCreated(String name) => '$name was created successfully.';

  // Record expense
  static const recordExpense = 'Record expense';
  static const recordExpenseSubtitle =
      'Money you spent from one of your wallets.';
  static const fieldWallet = 'Wallet';
  static const fieldAmount = 'Amount';
  static const fieldDate = 'Date';
  static const fieldCategory = 'Category (optional)';
  static const fieldComment = 'Comment (optional)';
  static const hintWallet = 'Select wallet';
  static const hintAmount = 'Enter amount';
  static const hintComment = 'Add a note';
  static const noCategory = 'No category';
  static const fieldSubcategory = 'Subcategory (optional)';
  static const noSubcategory = 'No subcategory';
  static const helperAmount =
      'How much you spent. More than 0, up to 2 decimal places.';
  static const helperDate = 'Only days of the current month can be picked.';
  static const categoriesFailed =
      'Could not load categories. You can still save without one.';
  static const errorWalletRequired = 'Choose a wallet.';
  static const errorAmountRequired = 'Enter an amount.';
  static const errorAmountInvalid =
      'Enter a number greater than 0, with up to 2 decimal places.';
  static const noWalletsForExpense =
      'Create a wallet first, then you can record an expense in it.';
  static String expenseRecorded(String amount, String wallet) =>
      'Expense of $amount recorded in $wallet.';
  static const fieldTitle = 'Title';
  static const hintTitle = 'e.g. Lunch';
  static const errorTitleRequired = 'Enter a title.';
  static const errorTitleTooLong = 'Use 100 characters or fewer.';

  // Record Income
  static const recordIncome = 'Add Income';
  static const recordIncomeSubtitle = "Record latest income you've got";
  static const helperAmountIncome =
      'How much you received. More than 0, up to 2 decimal places.';
  static const noWalletsForIncome =
      'Create a wallet first, then you can add income to it.';
  static const incomeCreated = 'New Income was created successfully.';

  // Transfer
  static const recordTransfer = 'Transfer to other wallet';
  static const transferButton = 'Transfer';
  static const fieldTransferWallets = 'Wallets';
  static const hintTransferWallets = 'Select Wallets';
  static const helperAmountTransfer =
      "*The transferred amount will be converted to match the destination wallet's currency";
  static const errorToWalletRequired = 'Choose a Wallet';
  static const errorAmountRequiredTransfer = 'Enter the amount';
  static const needTwoWalletsForTransfer =
      'A transfer needs two wallets. Create another one first.';
  static String transferTitle(String toWallet) => 'Transfer to $toWallet';
  static const transferTooltip = 'Transfer to other wallet';

  // Different currencies
  static String transferDifferentCurrencies(String from, String to) =>
      'These wallets use different currencies ($from → $to). '
      'The amount is converted at the latest available exchange rate.';
  static const conversionLoading = 'Getting the exchange rate...';
  static String conversionPreview(String amount, String converted) =>
      '$amount ≈ $converted';
  static String conversionRate(String rate, String date) =>
      'Rate $rate · rate of $date';
  static const conversionFailed = 'Could not get the exchange rate.';
  static String transferDoneSame(String amount, String toWallet) =>
      '$amount transferred to $toWallet.';
  static String transferDoneConverted(
    String sent,
    String received,
    String toWallet,
  ) => '$sent transferred to $toWallet. It arrived as $received.';

  // Top bar
  static const logOut = 'Log out';

  // Create category form
  static const createCategoryTitle = 'Add Category';
  static const createCategorySubtitle =
      'Group your transactions under a name and an icon.';
  static const fieldCategoryName = 'Name';
  static const hintCategoryName = 'e.g. Food';
  static const fieldCategoryIcon = 'Icon';
  static const fieldCategoryKind = 'Type';
  static const kindExpense = 'Expense';
  static const kindIncome = 'Income';
  static const errorCategoryNameEmpty = 'Enter a category name.';
  static const errorCategoryNameTooLong = 'Use 30 characters or fewer.';
  static const errorCategoryNameTaken = 'This name is already used.';
  static const errorCategoryIconEmpty = 'Pick an icon.';
  static const iconSelect = 'Select icon';
  static const iconSelected = 'Selected icon';
  static const markExpenseMandatory = 'Mark Expense as mandatory';

  // Used by the categories list in the next task
  static const mandatoryLabel = 'Mandatory';
  static const nonMandatoryLabel = 'Non-mandatory';
  static String categoryCreated(String name) => 'Category "$name" added.';

  // Manage categories
  static const yourCategories = 'Your Categories';
  static const backToWallet = 'Back to wallet';
  static const breadcrumbCategories = 'Categories';
  static const categoriesLoading = 'Loading categories...';
  static const categoriesErrorTitle = 'Could not load your categories.';
  static const categoriesEmpty = 'No categories yet. Use + to add one.';
  static const subcategoriesNote =
      'Subcategories stay grouped under their parent category.';
  static const addSubcategory = 'Add subcategory';
  static String subcategoryCount(int n) => n == 0
      ? 'No subcategories'
      : (n == 1 ? '1 subcategory' : '$n subcategories');
  static const categoryCreatedBanner = 'New Category was created successfully.';
  static String subcategoryAdded(String name, String parent) =>
      'Subcategory “$name” was added to $parent.';

  // Add subcategory form
  static const addSubcategoryTitle = 'Add subcategory';
  static String addSubcategorySubtitle(String parent) =>
      'Create a new subcategory under $parent.';
  static const fieldSubcategoryName = 'Subcategory name';
  static const hintSubcategoryName = 'e.g. Snacks';
  static const helperSubcategoryName =
      'Use a unique name within this category.';
  static const nameAvailable = 'This name is available.';
  static const errorSubcategoryNameEmpty = 'Enter a subcategory name.';
  static String subcategoryNameTaken(String existing, String parent) =>
      '“$existing” already exists in $parent. Choose a different name.';
  static const markSubcategoryMandatory = 'Mark subcategory as mandatory';
  static const addSubcategoryButton = 'Add subcategory';

  // Wallet details
  static const currentBalance = 'Current balance';
  static const thisMonth = 'THIS MONTH';
  static const income = 'Income';
  static const expenses = 'Expenses';
  static const operationIncome = 'Income';
  static const operationExpense = 'Expense';
  static const addIncome = 'Add Income';
  static const addExpense = 'Add Expense';
  static const addCategory = 'Add Category';
  static const manageCategories = 'Manage Categories';

  // Transactions
  static const transactions = 'Transactions';
  static String transactionsSubtitle(String month, int count) =>
      '$month · $count ${count == 1 ? 'transaction' : 'transactions'}';
  static const searchHint = 'Search';
  static const filterAll = 'All';
  static const colDescription = 'DESCRIPTION';
  static const colCategory = 'CATEGORY';
  static const colDate = 'DATE';
  static const colAmount = 'AMOUNT';
  static const transactionsLoading = 'Loading transactions...';
  static const transactionsEmpty = 'No transactions yet.';
  static const transactionsNoMatch = 'No transactions match your search.';
  static const transactionsError = 'Could not load transactions.';
  static const transferChip = 'Transfer';
  static String transferTo(String wallet) => 'Transfer to $wallet';
  static String transferFrom(String wallet) => 'Transfer from $wallet';

  // Transaction details / edit / delete
  static const expenseDetails = 'Expense details';
  static const incomeDetails = 'Income details';
  static const detailName = 'Name';
  static const detailComment = 'Comment';
  static const detailCategory = 'Category';
  static const detailSubcategory = 'Subcategory';
  static const detailMandatory = 'Mandatory';
  static const yes = 'Yes';
  static const no = 'No';
  static const saveChanges = 'Save changes';
  static const markOperationMandatory = 'Mark this expense as mandatory';
  static const operationUpdated = 'Transaction updated.';
  static const editTooltip = 'Edit';
  static const menuEdit = 'Edit';
  static const menuDelete = 'Delete';
  static const moreActions = 'More actions';
  static const deleteTitle = 'Delete transaction?';
  static String deleteMessage(String title) =>
      '“$title” will be removed and wallet balances will be recalculated. This cannot be undone.';
  static const deleteButton = 'Delete';
  static const deleting = 'Deleting...';
  static const deleteFailed = 'Could not delete. Try again.';
  static const operationDeleted = 'Transaction deleted.';

  // Temporary, until those tasks are built
  static const recordFormComingSoon = 'The record form is the next task.';
  static const logOutComingSoon = 'Log out comes with the login screen.';

  // Sign up
  static const signupTitle = 'Create your account';
  static const fieldUsername = 'Username';
  static const fieldConfirmPassword = 'Confirm password';
  static const hintUsername = 'Choose a username';
  static const hintNewPassword = 'Create a password';
  static const hintConfirmPassword = 'Re-enter your password';
  static const helperUsername = '3 to 30 characters, no spaces and no @.';
  static const registering = 'Registering...';
  static const haveAccount = 'Already have an account?';
  static const logInLink = 'Log in';
  static const errorEmailInvalid = 'Enter a valid email address.';
  static const errorEmailTooLong = 'Email can be at most 255 characters.';
  static const errorUsernameRequired = 'Enter a username.';
  static const errorUsernameLength = 'Use 3 to 30 characters.';
  static const errorUsernameSpaces = 'Username cannot contain spaces.';
  static const errorUsernameAt = 'Username cannot contain @.';
  static const errorNewPasswordRequired = 'Create a password.';
  static const errorPasswordShort = 'Use at least 8 characters.';
  static const errorPasswordLong = 'Use 128 characters or fewer.';
  static const errorPasswordLetters = 'Add at least one digit or symbol.';
  static const errorConfirmRequired = 'Re-enter your password.';
  static const errorPasswordsDiffer = 'Passwords do not match.';
  static const signupEmailNotSent = 'Could not send the email. Try again.';

  // Verification code
  static const confirmCodeTitle = 'Enter Confirmation Code';
  static String codeSentTo(String email) =>
      'Enter the code that we sent to: $email';
  static const fieldVerificationCode = 'Enter the verification code';
  static const hintVerificationCode = 'Enter verification code';
  static const errorCodeRequired = 'Enter the verification code';
  static const errorCodeInvalid = 'Invalid verification code';
  static String errorCodeWrong(int left) =>
      'Invalid verification code. $left ${left == 1 ? 'try' : 'tries'} left.';
  static const confirm = 'Confirm';
  static const confirming = 'Confirming...';
  static const resendCode = 'Resend Code';
  static String resendCodeIn(int seconds) => 'Resend Code in ${seconds}s';
  static const resending = 'Sending...';
  static const codeResent = 'We sent a new code to your email.';
  static const accountCreated = 'Account created. You can log in now.';
  static const signupCodeExpired =
      'The code has expired. Please register again.';
  static const signupLost =
      'This sign-up is no longer pending. Please register again.';
  static const signupTooManyTries =
      'Too many wrong codes. Please register again.';

  // Login
  static const loginTitle = 'Welcome back';
  static const fieldEmail = 'Email';
  static const fieldPassword = 'Password';
  static const hintEmail = 'you@example.com';
  static const hintPassword = 'Enter your password';
  static const logIn = 'Log in';
  static const loggingIn = 'Logging in...';
  static const noAccount = "Don't have an account?";
  static const register = 'Register';
  static const registerComingSoon = 'Registration is not available yet.';
  static const errorEmailRequired = 'Enter your email.';
  static const errorPasswordRequired = 'Enter your password.';
  static const loginWrongCredentials = 'Incorrect email or password.';
  static const loginUnavailable =
      'Could not reach the server. Please try again.';
  static const sessionExpiredTitle = 'Your session has timed out';
  static const sessionExpiredMessage =
      'Recent changes are not saved\nPlease login again to continue';
  static const sessionExpiredOk = 'OK';

  // Settings
  static const navSettings = 'Settings';
  static const settingsTitle = 'Settings';
  static const backToWalletsButton = 'Back to Wallets';
  static const onThisPage = 'ON THIS PAGE';
  static const settingsLoading = 'Loading your settings...';
  static const settingsLoadFailed = 'Could not load your settings.';
  static const settingsAccount = 'Account';
  static const settingsAccountSubtitle = 'Your personal details.';
  static const editProfile = 'Edit profile';
  static const settingsCurrency = 'Currency';
  static const settingsCurrencySubtitle =
      'Wallets and transactions keep their own currency.';
  static const mainCurrency = 'Main currency';
  static const selectMainCurrency = 'Select currency';
  static const searchCurrency = 'Search currency';
  static const inYourWallets = 'IN YOUR WALLETS';
  static const otherCurrencies = 'OTHER CURRENCIES';
  static const noCurrencyFound = 'No currency found.';
  static String walletCount(int n) => '$n wallets';
  static const currencyHistory = 'Currency history';
  static const currencyHistoryNote =
      'Exchange rates for your main currency over the past months, and every time you changed it.';
  static const viewCurrencyHistory = 'View currency history';
  static const settingsNotifications = 'Notifications';
  static const settingsNotificationsSubtitle =
      'Choose what we remind you about.';
  static const notifyPlan = 'Plan reminders';
  static const notifyPlanNote =
      "Remind me to create next month's plan on the 1st.";
  static const notifyLimit = 'Category limit alerts';
  static const notifyLimitNote =
      'Tell me when a category reaches 80% of its planned limit.';
  static const notifyRecurring = 'Recurring operations';
  static const notifyRecurringNote =
      'Tell me when a recurring payment or income is recorded.';
  static const settingsSecurity = 'Security';
  static const settingsSecuritySubtitle = 'Keep your account safe.';
  static const password = 'Password';
  static const changePassword = 'Change password';
  static const activeSessions = 'Active sessions';
  static const logOutAllDevices = 'Log out of all devices';
  static const settingsDanger = 'Danger zone';
  static const settingsDangerSubtitle = "Actions here can't be undone.";
  static const deleteAccount = 'Delete account';
  static const deleteAccountNote =
      'Permanently delete your account, wallets and all transactions.';

  // Change main currency
  static String changeCurrencyTitle(String code) =>
      'Change main currency to $code?';
  static String changeCurrencySubtitle(String code) =>
      'All totals will be converted and shown in $code from now on.';
  static const todaysRate = "today's rate";
  static String rateOfDay(String date) => 'rate of $date';
  static String totalsShownIn(String code) =>
      'Statistics and Plannings totals are shown in $code.';
  static String planConverted(String code) =>
      'Your current plan is converted to $code.';
  static String walletsKeepCurrency(String name, String code) =>
      'Wallets keep their own currency — $name stays in $code.';
  static const walletsKeepCurrencyShort = 'Wallets keep their own currency.';
  static const pastMonthsRate =
      'Past months use the exchange rate of their own month.';
  static String changeTo(String code) => 'Change to $code';
  static const changing = 'Changing...';
  static String currencySet(String code) => 'Main currency set to $code.';
  static String currencyChanged(String code) =>
      'Main currency changed to $code. Totals in Statistics and Plannings are now shown in $code.';
  static String currencyChangedBack(String code) =>
      'Main currency changed back to $code.';
  static const undo = 'Undo';

  // Total balance
  static const totalBalance = 'TOTAL BALANCE';
  static String mainCurrencyPill(String code) => '$code · main currency';
  static String acrossWallets(int n) =>
      'Across $n ${n == 1 ? 'wallet' : 'wallets'} · converted at today\'s rates';
  static const byWallet = 'By wallet';
  static String heldAs(String amount, String code) => 'Held as $amount $code';
  static const loadingTotal = 'Loading total balance...';
  static const totalLoadFailed = 'Could not load the total balance.';
  static const totalUnavailable = 'Total balance is not available';
  static String totalNotConverted(String names) =>
      'There is no exchange rate for: $names. A total that leaves a wallet out would be wrong, so none is shown.';

  // Plannings / recurring
  static const navPlannings = 'Plannings';
  static const planningsTitle = 'Plannings';
  static const planningsSubtitle =
      'Regular payments and income that are recorded automatically.';
  static const newRecurring = 'New recurring';
  static const tabMonthlyPlan = 'Monthly plan';
  static const tabPlanVsActual = 'Plan vs actual';
  static const tabRecurring = 'Recurring';
  static const tabComingSoon = 'This part of Plannings comes in a later task.';

  static const recurringRunTime = '09:00';
  static const recurringIncomeCard = 'Recurring income / month';
  static const recurringExpenseCard = 'Recurring expenses / month';
  static const recurringNextUpLabel = 'Next up';
  static String recurringNextUp(String title) => 'Next up · $title';
  static const recurringNothingScheduled = 'Nothing scheduled';
  static const recurringNoneActive = 'None active';
  static String recurringActiveCount(int n) => '$n active';
  static String recurringPausedCount(int n) => '$n paused';
  static String recurringOnDay(String title, String day) =>
      '$title on the $day';
  static String recurringIn(int days) =>
      days <= 0 ? 'today' : (days == 1 ? 'tomorrow' : 'in $days days');

  static const scheduledOperations = 'Scheduled operations';
  static String scheduledSubtitle(int n) =>
      '$n ${n == 1 ? 'operation' : 'operations'} · recorded at $recurringRunTime on the scheduled day';
  static const colName = 'NAME';
  static const colWallet = 'WALLET';
  static const colRepeats = 'REPEATS';
  static const colNext = 'NEXT';
  static const colStatus = 'STATUS';
  static String repeatsMonthly(String day) => 'Monthly · on the $day';
  static const statusActive = 'Active';
  static const recurringPaused = 'Paused';
  static const recurringFinished = 'Completed';
  static const recurringNoEnd = 'No end date';
  static String recurringEnds(String date) => 'Ends $date';
  static String recurringPayments(int done, int max) =>
      '$done of $max payments';

  static const recurringEmptyTitle = 'No recurring operations yet';
  static const recurringEmptyMessage =
      'Schedule rent, a salary or a subscription once, and it is recorded for you.';
  static const newRecurringOperation = 'New recurring operation';
  static const recurringLoadFailed =
      'Could not load your recurring operations.';
  static const recurringLoading = 'Loading recurring operations...';
  static const recurringNoMatch = 'No operations in this view.';
  static String recurringScheduled(String title, String amount, String date) =>
      '$title is scheduled. The first payment of $amount will be recorded automatically on $date.';
  static String recurringScheduledNoDate(String title) =>
      '$title is scheduled.';
  static const recurringUpdateFailed = 'Could not update. Try again.';
  static const recurringGone = 'This recurring operation no longer exists.';

  static String deleteRecurringTitle(String title) => 'Delete “$title”?';
  static const deleteRecurringMessage =
      "Future payments won't be recorded anymore. Transactions that were already recorded stay in your wallet.";
  static String recurringDeleted(String title) => '“$title” was deleted.';

  // New recurring operation form
  static const newRecurringTitle = 'New recurring operation';
  static const newRecurringSubtitle =
      'Set it once and it is recorded automatically.';
  static const saveRecurring = 'Save recurring';
  static const fieldRecurringName = 'Name';
  static const hintRecurringName = 'e.g. Mortgage, Salary, Netflix';
  static const fieldCategoryRequired = 'Category';
  static const hintCategorySelect = 'Select category';
  static const fieldSubCategoryRequired = 'Sub Category';
  static const hintSubCategorySelect = 'Select sub category';
  static const fieldRepeats = 'Repeats';
  static const repeatMonthly = 'Monthly';
  static const fieldOnDay = 'On day';
  static const hintDay = 'Select day';
  static String dayOfEachMonth(String day) => '$day of each month';
  static const helperDayShort = 'In shorter months it runs on the last day.';
  static const fieldStartsOn = 'Starts on';
  static const fieldEnds = 'Ends';
  static const endsNever = 'Never';
  static const endsOnDate = 'On date';
  static const endsAfter = 'After...';
  static const fieldEndDate = 'End date';
  static const hintEndDate = 'Pick a date';
  static const fieldPayments = 'Number of payments';
  static const hintPayments = 'e.g. 12';
  static const suffixPayments = 'payments';
  static const countInPlan = 'Count it in my monthly plan';
  static const helperCountInPlan =
      "Keeps this category's planned limit at or above this amount.";
  static const noWalletsForRecurring =
      'Create a wallet first, then you can schedule operations for it.';

  static const errorRecurringName = 'Enter a name for this operation.';
  static const errorRecurringAmount = 'Enter an amount greater than 0.';
  static const errorCategoryChoose = 'Choose a category.';
  static const errorSubCategoryChoose = 'Choose a sub category.';
  static const errorDayChoose = 'Choose a day of the month.';
  static const errorEndDateRequired = 'Pick an end date.';
  static const errorPayments = 'Enter a whole number from 1 to 1000.';

  // Plans
  static const planSubtitleNone = 'Plan each month before it starts.';
  static String planSubtitle(String month) => 'Your plan for $month';
  static String createPlan(String month) => 'Create $month plan';
  static String editPlanTitle(String month) => 'Edit $month plan';
  static String startFromPrevious(String month) => 'Start from $month’s plan';
  static const editPlan = 'Edit plan';
  static String monthDraft(String monthYear) => '$monthYear · Draft';
  static String monthEditing(String monthYear) => '$monthYear · Editing';
  static String stepOf(int n) => 'STEP $n OF 4';
  static const stepCompleted = 'Completed';
  static String stepInProgress(int n) => 'Step $n · In progress';
  static String stepN(int n) => 'Step $n';
  static const stepIncome = 'Expected income';
  static const stepSavings = 'Savings goal';
  static const stepSpending = 'Spending plan';
  static const stepReview = 'Review & confirm';
  static const planStep1Title = 'How much do you expect to receive?';
  static const planStep2Title = 'Set your savings goal';
  static const planStep3Title = 'Plan your spending';
  static const planStep4Title = 'Review and confirm your plan';
  static String useAmountsFrom(String month) => 'Use $month amounts';
  static String copyLimitsFrom(String month) => 'Copy $month limits';
  static String planNoPrevious(String month) =>
      'There is no plan for $month to copy from.';
  static const planNothingToCopy = 'Nothing to copy for these categories.';
  static const addIncomeCategory = '+ Add income category';
  static const addExpenseCategory = '+ Add expense category';
  static const allCategoriesInPlan = 'All categories are already in your plan.';
  static const totalExpectedIncome = 'Total expected income';
  static const totalPlanned = 'Total planned';
  static const planBack = 'Back';
  static const planContinue = 'Continue';
  static const planContinueReview = 'Continue to review';
  static const planConfirmSave = 'Confirm and save plan';
  static const planSaving = 'Saving plan...';
  static const planAmountHint = '0.00';
  static const planErrorIncomeEmpty =
      'Enter an expected amount, or remove this category.';
  static const planErrorLimitEmpty = 'Enter a limit, or remove this category.';
  static const planErrorNumbers = 'Use numbers only, e.g. 450.00.';
  static String planFieldsNeedAttention(int n) =>
      '$n ${n == 1 ? 'field needs' : 'fields need'} your attention';
  static const planIncomeFixMessage =
      "Enter a valid amount for every income category in your plan, or remove the ones you don't need.";
  static String planNeedsFixes(int n) =>
      'Your plan needs $n ${n == 1 ? 'fix' : 'fixes'}';
  static String planOverBy(String amount, String currency) =>
      "You've planned $amount $currency more than you have available";
  static String planBelowRecurring(String names) =>
      '$names ${names.contains(',') ? 'are' : 'is'} lower than a recurring payment in that category';
  static const planFillLimits =
      'Enter a valid limit for every category, or remove the ones you don’t need';
  static String planErrorBelowRecurring(
    String what,
    String amount,
    String currency,
  ) => "Can't be lower than $what ($amount $currency).";
  static String planRecurringCounted(int n) =>
      '$n recurring ${n == 1 ? 'payment is' : 'payments are'} already counted in your limits. Limits can’t go below them.';
  static const planManage = 'Manage';
  static const planSavingsLabel = 'Savings goal';
  static String planSavingsOverIncome(String amount, String currency) =>
      'Your savings goal can’t be more than your expected income ($amount $currency). Lower the goal, or go back and add income.';
  static String planLastMonthSaved(
    String planned,
    String saved,
    String currency,
  ) =>
      'Last month you planned to save $planned $currency and actually saved $saved $currency.';
  static const planSummary = 'Plan summary';
  static String planSummaryLive(String monthYear) =>
      '$monthYear · updates as you type';
  static const sumExpectedIncome = 'Expected income';
  static const sumSavingsGoal = '− Savings goal';
  static const sumAvailable = 'Available to spend';
  static const sumPlanned = '− Planned spending';
  static const sumLeft = 'Left to allocate';
  static String sumSavingsPct(int p) => 'Savings $p%';
  static String sumSpendingPct(int p) => 'Spending $p%';
  static String sumOverPct(int p) => 'Over-planned $p%';
  static String sumNotPlannedPct(int p) => 'Not planned yet $p%';
  static const reviewEdit = 'Edit';
  static const reviewTotal = 'Total';
  static const reviewNoGoal = 'No savings goal set.';
  static const reviewGoalRow = 'Amount to set aside';
  static const planSaveFailed = 'Could not save your plan. Try again.';
  static const planLoadFailed = 'Could not load the plan.';
  static const discardTitle = 'Discard this plan?';
  static String discardMessage(int done, String month) =>
      'You’ve completed $done of 4 steps. If you leave now, your $month plan won’t be saved and you’ll start again next time.';
  static const keepEditing = 'Keep editing';
  static const discardPlan = 'Discard plan';
  static const breadcrumbCreatePlan = 'Create plan';
  static String planSavedBanner(String month) =>
      'Your $month plan is saved. We’ll compare it with your real transactions as they come in.';
  static const planSavedJustNow = ' · saved just now';
  static String planRangeDay(String range, int day, int last) =>
      '$range · Day $day of $last';
  static String planRangeNone(String range) => '$range · No plan yet';
  static const planExpectedIncomeCard = 'Expected income';
  static String planReceivedSoFar(String amount) => '$amount received so far';
  static String planPctOfIncome(int p) => '$p% of expected income';
  static const planNoGoal = 'No savings goal set';
  static const planPlannedSpendingCard = 'Planned spending';
  static String planSpentAmount(String amount) => '$amount spent';
  static const planLeftToSpend = 'Left to spend this month';
  static String planPerDay(String amount, String currency, int days) =>
      '$amount $currency per day for the next $days ${days == 1 ? 'day' : 'days'}';
  static const planNothingLeft = 'Nothing left to spend';
  static const planLastDay = 'Last day of the month';
  static const spendingPlan = 'Spending plan';
  static String categoriesOver(int n) =>
      '$n ${n == 1 ? 'category' : 'categories'} over plan';
  static const colPlanned = 'PLANNED';
  static const colSpent = 'SPENT';
  static const colProgress = 'PROGRESS';
  static const colLeft = 'LEFT';
  static const addCategoryToPlan = '+ Add category to plan';
  static const planIncomePanelSub = 'Received vs. expected per income category';
  static const totalExpected = 'Total expected';
  static String nextPayment(String date) => 'Next payment ~$date';
  static const goalOnTrack = 'On track';
  static const goalOffTrack = 'Off track';
  static const pastPlans = 'Past plans';
  static String pastSpent(String spent, String planned) =>
      'Spent $spent of $planned planned';
  static String pastSaved(String amount, String currency) =>
      'Saved $amount $currency';
  static String pastGoal(String amount) => 'Goal $amount';
  static const goalReached = 'Goal reached';
  static const goalMissed = 'Goal missed';
  static const viewPlan = 'View';
  static const addToPlanTitle = 'Add category to plan';
  static const addToPlanSubtitle =
      'Set a limit for another expense category this month.';
  static const addToPlanButton = 'Add to plan';
  static const fieldLimit = 'Limit';
  static const errorLimitRequired = 'Enter a limit.';
  static const noCategoriesToAdd =
      'Every expense category already has a limit in this plan.';

  // Months (planning and statistics)
  static const breadcrumbAllPlans = 'All plans';
  static const seeAllPlans = 'See all plans';
  static const planSubtitleClosed = 'Closed months can’t be planned any more.';
  static String planRangeClosed(String range) => '$range · Closed';
  static String planRangeUpcoming(String range) => '$range · Upcoming';
  static String planClosedBanner(String month) =>
      '$month is closed. You can look at this plan, but it can’t be changed.';
  static String planNoneClosedTitle(String month) => 'No plan for $month';
  static const planNoneClosedMessage =
      'This month is over, so a plan can’t be made for it.';
  static const planMonthClosedShort = 'Month closed';
  static String planReceivedTotal(String amount) => '$amount received';
  static const allPlansTitle = 'All plans';
  static const allPlansSubtitle = 'Every month you have planned, newest first.';
  static const backToPlan = 'Back to plan';
  static const noPlansTitle = 'No plans yet';
  static const noPlansMessage =
      'Create your first plan from the Monthly plan tab.';
  static const goToMonthlyPlan = 'Go to Monthly plan';
  static const monthCurrent = 'Current';
  static const monthUpcoming = 'Upcoming';
  static String upcomingSub(String planned, String income) =>
      'Planned $planned · Expected income $income';
  static String planGoalLine(String amount, String currency) =>
      'Goal $amount $currency';

  // Plan vs actual
  static const pvaSubtitle = 'See how well you stuck to your plan.';
  static String pvaRangeClosed(String range) => '$range · Month closed';
  static String pvaNoPlanTitle(String monthYear) => 'No plan for $monthYear';
  static const pvaIncome = 'Income';
  static const pvaSpent = 'Spent';
  static const pvaSaved = 'Saved';
  static String pvaViewStats(String month) => 'View $month statistics';
  static String pvaGoToPlan(String month) => 'Go to $month plan';
  static const pvaSpendingCard = 'Spending';
  static const pvaExpected = 'Expected';
  static const pvaReceived = 'Received';
  static const pvaPlanned = 'Planned';
  static const pvaGoal = 'Goal';
  static const pvaOnPlan = 'On plan';
  static String pvaAmountMore(String a) => '$a more';
  static String pvaAmountLess(String a) => '$a less';
  static String pvaAmountToGo(String a) => '$a to go';
  static String pvaAmountUnder(String a) => '$a under';
  static String pvaAmountOver(String a) => '$a over';
  static String pvaAmountLeft(String a) => '$a left';
  static const pvaInProgress = 'In progress';
  static const pvaIncomeAsExpected = 'Everything came in as expected.';
  static String pvaIncomeBrought(String name, String a) =>
      '$name brought $a more';
  static String pvaIncomeShort(String name, String a) => '$name $a less';
  static const pvaOtherIncome = 'Other income';
  static String pvaUsedPct(int p) => 'You used $p% of your spending plan.';
  static const pvaNothingPlanned = 'No spending was planned for this month.';
  static const pvaNoGoal = 'No savings goal was set for this month.';
  static const pvaSavedExactly = 'You saved exactly your goal.';
  static String pvaSavedMore(String a, String cur, int p) =>
      'Saved $a $cur more than your goal ($p%).';
  static String pvaSavedLess(String a, String cur, int p) =>
      'Saved $a $cur less than your goal ($p%).';
  static const pvaByCategory = 'Spending by category';
  static const pvaLegendPlanned = 'Planned';
  static const pvaLegendActual = 'Actual';
  static const pvaLegendOver = 'Over plan';
  static const pvaColBars = 'PLANNED VS ACTUAL';
  static const pvaColActual = 'ACTUAL';
  static const pvaColDifference = 'DIFFERENCE';
  static const pvaColResult = 'RESULT';
  static String pvaOverPct(int p) => 'Over $p%';
  static const pvaUnder = 'Under';
  static const pvaNotPlanned = 'Not planned';
  static String pvaUsed(int p) => '$p% used';
  static const pvaTotal = 'Total';
  static const pvaOther = 'Other (no category)';
  static const pvaEmptyTable = 'Nothing was planned or spent this month.';
  static const pvaNoRates =
      'The actual amounts can’t be shown because an exchange rate is missing.';

  // Statistics
  static const navStatistics = 'Statistics';
  static const statsTitle = 'Statistics';
  static const statsMonthlySummary = 'Monthly summary';
  static const statsCategoryBreakdown = 'Category breakdown';
  static const statsIncome = 'Income';
  static const statsExpenses = 'Expenses';
  static const statsResult = 'Result';
  static const statsExpensesByCategory = 'Expenses by category';
  static const statsIncomeByCategory = 'Income by category';
  static const statsNoExpenses = 'No expenses this month.';
  static const statsNoIncome = 'No income this month.';
  static const statsYearOverview = 'Year overview';
  static const statsViewing = 'Viewing';
  static const statsInProgress = 'In progress';
  static const statsYtdIncome = 'Total income · year to date';
  static const statsYtdExpenses = 'Total expenses · year to date';
  static const statsNetThisYear = 'Total net this year';
  static const statsPositiveMonths = 'Positive months';
  static const statsBestMonth = 'Best month';
  static const statsAvgSpending = 'Avg. monthly spending';
  static const statsLoading = 'Loading...';
  static const statsLoadFailed = 'Could not load this section.';
  static String statsCategories(int n) =>
      '$n ${n == 1 ? 'category' : 'categories'}';
  static String statsTransactions(int n) =>
      '$n ${n == 1 ? 'transaction' : 'transactions'}';
  static String statsOf(int a, int b) => '$a of $b';

  // --- Edit and delete wallet
  static const walletMenuEdit = 'Edit';
  static const walletMenuDelete = 'Delete';
  static const editWalletTitle = 'Edit wallet details';
  static const fieldNameRequired = 'Name';
  static const errorNameRequired = 'Enter a name.';
  static const helperNameEdit = 'Maximum 50 characters. Names must be unique.';
  static String walletCurrencyLocked(int n) =>
      'This wallet has $n ${n == 1 ? 'operation' : 'operations'}, so its currency cannot be changed.';
  static const walletCurrencyLockedGeneric =
      'This wallet has operations, so its currency cannot be changed.';
  static const changesSaved = 'Changes saved successfully';
  static const deleteWalletTitle = 'Delete Wallet';
  static const deleteWalletMessage =
      'Are you sure you want to delete this wallet? This action cannot be undone.';
  static const walletHasOperations =
      'This wallet has operations, so it cannot be deleted.';
  static const deleteWalletFailed =
      'Could not delete the wallet. Please try again.';
  static const walletGone = 'This wallet no longer exists.';
  static const deleteAction = 'Delete';
  static const closeAction = 'Close';
  static String walletDeleted(String name) => '$name was deleted successfully.';
  static String walletBalanceLocked(int n) =>
      'This wallet has $n ${n == 1 ? 'operation' : 'operations'}, so its starting balance cannot be changed.';
  static const walletBalanceLockedGeneric =
      'This wallet has operations, so its starting balance cannot be changed.';

  // Edit, delete and rearrange categories
  static const categoryMenuEdit = 'Edit';
  static const categoryMenuDelete = 'Delete';
  static const dragToReorder = 'Drag to reorder';

  static const editCategoryTitle = 'Edit category';
  static const editCategorySubtitle = 'Update the name of this category.';
  static const fieldCategoryNameEdit = 'Category name';
  static const helperEditCategory =
      'Your subcategories will stay in this category.';
  static const categoryGone = 'This category no longer exists.';
  static String categoryUpdated(String name) => 'Category “$name” was updated.';

  static const deleteCategoryTitle = 'Delete category?';
  static String deleteCategoryMessage(String name, int subcategories) =>
      subcategories == 0
      ? 'Delete “$name”? This cannot be undone.'
      : 'Delete “$name” and its $subcategories ${subcategories == 1 ? 'subcategory' : 'subcategories'}? This cannot be undone.';
  static const deleteCategoryAction = 'Delete category';
  static const categoryInUse =
      'This category has operations, so it cannot be deleted.';
  static const deleteCategoryFailed =
      'Could not delete the category. Please try again.';
  static String categoryDeleted(String name) => 'Category “$name” was deleted.';

  static const categoriesReorderFailed =
      'Could not save the new order. The categories are back in their old order.';

  // Password recovery
  static const recoverLink = 'Forgot Password?';
  static const recoverForgotTitle = 'Forgot Password?';
  static const recoverTitle = 'Recover Your Account';
  static const recoverEmailSubtitle =
      'Provide the email address associated with your account to recover your account';
  static const recoverHintEmail = 'Enter your email';
  static const recoverAccount = 'Recover account';
  static const recoverSending = 'Sending recovery code...';
  static const recoverChecking = 'Checking code...';
  static const recoverSaving = 'Saving...';
  static const recoverBackToLogin = 'Back to Login';
  static const recoverCodeSubtitle =
      'We’ve sent a recovery code through your email. Please check your inbox and enter the provided recovery code to continue';
  static const recoverFieldCode = 'Recovery code';
  static const recoverHintCode = 'Enter recovery code';
  static const recoverResend = 'Resend code';
  static String recoverResendIn(int seconds) => 'Resend code in ${seconds}s';
  static String recoverResent(String email) => 'A new code was sent to $email.';
  static const recoverFieldNewPassword = 'New password';
  static const recoverFieldConfirmPassword = 'Confirm new password';
  static const recoverHintPassword = 'Enter your password';
  static const recoverSavePassword = 'Save password';
  static const recoverEmailNotRegistered =
      'Cannot find account associated with this email.';
  static const recoverCodeWrong = 'Invalid recovery code.';
  static const recoverCodeUnusable =
      'This recovery code can no longer be used. Request a new one.';
  static const recoverDone =
      'Your password was changed. Log in with the new password.';

  // --- Currency history
  static const backToSettings = 'Back to Settings';
  static const historyIntro =
      'How the exchange rate for your main currency has moved, and when you changed it.';
  static const historyShowing = 'Showing';
  static String historyPair(String from, String symbol, String to) =>
      '1 $from in $symbol $to';
  static String historyMainPill(String code) => 'Main currency: $code';
  static const range3 = '3 months';
  static const range6 = '6 months';
  static const range12 = '12 months';

  static const historyLoading = 'Loading exchange rates...';
  static const historyFailedTitle = 'Couldn’t load exchange rates';
  static const historyFailedMessage =
      'We couldn’t reach the exchange-rate service. Check your connection and try again. Your main currency and totals aren’t affected.';
  static const historyEmptyTitle = 'No exchange rates for this period yet';
  static String historyEmptyMessage(String from, String to) =>
      'No $from → $to rates are saved for these months. Rates are saved once a day, so the history grows over time.';
  static const historyNoMainTitle = 'No main currency yet';
  static const historyNoMainMessage =
      'Create a wallet or choose a main currency in Settings to see how its exchange rate has moved.';
  static const historyGoToSettings = 'Go to Settings';
  static const historyNoOtherTitle = 'Nothing to compare with';
  static const historyNoOtherMessage =
      'There is no other currency to show the rate against.';

  static String historyToday(String date) => 'Today · $date';
  static String historyLatest(String date) => 'Latest · $date';
  static String historyPer(String to, String from) => '$to per 1 $from';
  static const sinceYesterday = 'since yesterday';
  static String sinceDate(String date) => 'since $date';
  static String changeSince(String month) => 'Change since $month';
  static const lowestHighest = 'Lowest – highest';
  static String lowHigh(String low, String high) => 'Low $low · High $high';
  static String buysMore(String from, String to) => '1 $from buys more $to';
  static String buysFewer(String from, String to) => '1 $from buys fewer $to';
  static String buysSame(String from, String to) => '1 $from buys the same $to';
  static const needTwoMonths = 'Needs at least two months of data.';

  static String chartTitle(String from, String to) => '1 $from in $to';
  static String chartSubtitle(String kind, String period) => '$kind · $period';
  static const dailyRate = 'Daily rate';
  static const viewDaily = 'Daily';
  static const viewMonthly = 'Monthly';
  static const monthlyAverage = 'Monthly average';
  static const monthlyRates = 'Monthly rates';
  static String monthlyRatesSub(String from, String to) =>
      '1 $from in $to for each month';
  static const dailyRates = 'Daily rates';
  static String dailyRatesSub(String from, String to) =>
      '1 $from in $to for each day';
  static const colRate = 'RATE';
  static String showingRows(int from, int to, int total) =>
      'Showing $from–$to of $total';
  static const colMonth = 'MONTH';
  static const colAverage = 'AVERAGE';
  static const colHigh = 'HIGH';
  static const colLow = 'LOW';
  static const colChange = 'CHANGE';
  static const soFar = 'so far';

  static const currencyChangesTitle = 'Your main currency changes';
  static const currencyChangesSubtitle =
      'Every time the main currency of your account was set or changed.';
  static String mainSetTo(String code) => 'Main currency set to $code';
  static String mainChangedTo(String code, String from) =>
      'Main currency changed from $from to $code';
  static const currentBadge = 'Current';
  static const wantToSwitch = 'Want to switch? Change your main currency in ';
  static const settingsCurrencyLink = 'Settings › Currency';
}
