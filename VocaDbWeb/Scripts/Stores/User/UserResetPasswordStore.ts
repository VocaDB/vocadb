import { UserRepository } from '@/Repositories/UserRepository';
import { action, makeObservable, observable, runInAction } from 'mobx';

export class UserResetPasswordStore {
	@observable errors?: Record<string, string[]>;
	@observable newPass = '';
	@observable newPassAgain = '';
	@observable requestValid = true;
	@observable submitting = false;

	constructor(
		private readonly userRepo: UserRepository,
		private readonly requestId: string,
	) {
		makeObservable(this);
	}

	@action checkRequest = async (): Promise<void> => {
		try {
			await this.userRepo.checkPasswordResetRequest({
				requestId: this.requestId,
			});
		} catch (error: any) {
			// Only a 404 proves the link is bad. The server checks it again on submit.
			if (error.response?.status === 404) {
				runInAction(() => {
					this.requestValid = false;
				});
			}
		}
	};

	@action submit = async (): Promise<void> => {
		this.submitting = true;

		try {
			await this.userRepo.resetPassword({
				newPass: this.newPass,
				requestId: this.requestId,
			});
		} catch (error: any) {
			runInAction(() => {
				this.errors = undefined;

				if (error.response?.status === 400)
					this.errors = error.response.data.errors;
				else if (error.response?.status === 404) this.requestValid = false;
			});

			throw error;
		} finally {
			runInAction(() => {
				this.submitting = false;
			});
		}
	};
}
